using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.AspNetCore.SignalR.Client;

namespace ChatSystem.Desktop
{
    public partial class MainWindow : Window
    {
        private HubConnection? _hubConnection;
        private HttpClient _httpClient;
        private string _serverUrl = "";
        private int _currentUserId;
        private string _currentUsername = "";
        private readonly CookieContainer _cookieContainer = new CookieContainer();

        // 当前聊天状态
        private int _chatTargetId;
        private string _chatTargetName = "";
        private bool _isGroupChat;

        // --- JSON 模型 ---
        private class ApiResult { [JsonPropertyName("success")] public bool Success { get; set; } [JsonPropertyName("message")] public string? Message { get; set; } }
        private class LoginResult : ApiResult { [JsonPropertyName("userId")] public int UserId { get; set; } [JsonPropertyName("username")] public string? Username { get; set; } }

        private class ChatItem { [JsonPropertyName("id")] public int Id { get; set; } [JsonPropertyName("username")] public string Username { get; set; } = ""; public override string ToString() => Username; }
        private class GroupItem { [JsonPropertyName("id")] public int Id { get; set; } [JsonPropertyName("groupName")] public string GroupName { get; set; } = ""; [JsonPropertyName("createdAt")] public string CreatedAt { get; set; } = ""; [JsonPropertyName("memberCount")] public int MemberCount { get; set; } public override string ToString() => GroupName; }
        private class PendingItem { [JsonPropertyName("id")] public int Id { get; set; } [JsonPropertyName("senderId")] public int SenderId { get; set; } [JsonPropertyName("senderName")] public string SenderName { get; set; } = ""; public override string ToString() => SenderName; }

        private class MsgItem
        {
            [JsonPropertyName("id")] public int Id { get; set; }
            [JsonPropertyName("senderId")] public int SenderId { get; set; }
            [JsonPropertyName("content")] public string Content { get; set; } = "";
            [JsonPropertyName("sendTime")] public string SendTime { get; set; } = "";
            [JsonPropertyName("type")] public int Type { get; set; }
        }

        private class HistoryItem
        {
            [JsonPropertyName("id")] public int Id { get; set; }
            [JsonPropertyName("senderId")] public int SenderId { get; set; }
            [JsonPropertyName("content")] public string Content { get; set; } = "";
            [JsonPropertyName("sendTime")] public string SendTime { get; set; } = "";
            [JsonPropertyName("type")] public int Type { get; set; }
            public string SenderName { get; set; } = "";
            public string TargetDesc { get; set; } = "";
        }

        public MainWindow()
        {
            InitializeComponent();
            var handler = new HttpClientHandler { CookieContainer = _cookieContainer };
            _httpClient = new HttpClient(handler);
        }

        // ========== 导航 ==========
        private void SetNavActive(Button active)
        {
            foreach (var btn in new[] { btnNavChat, btnNavFriend, btnNavGroup, btnNavHistory })
            {
                btn.Background = btn == active ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0b5ed7")) : Brushes.Transparent;
            }
        }

        private void HideAllViews()
        {
            ChatView.Visibility = Visibility.Collapsed;
            FriendView.Visibility = Visibility.Collapsed;
            GroupView.Visibility = Visibility.Collapsed;
            HistoryView.Visibility = Visibility.Collapsed;
        }

        private async void BtnNavChat_Click(object sender, RoutedEventArgs e) { SetNavActive(btnNavChat); HideAllViews(); ChatView.Visibility = Visibility.Visible; await LoadChatFriends(); await LoadChatGroups(); }
        private void BtnNavFriend_Click(object sender, RoutedEventArgs e) { SetNavActive(btnNavFriend); HideAllViews(); FriendView.Visibility = Visibility.Visible; ShowFriendList(); }
        private void BtnNavGroup_Click(object sender, RoutedEventArgs e) { SetNavActive(btnNavGroup); HideAllViews(); GroupView.Visibility = Visibility.Visible; LoadGroups(); }
        private void BtnNavHistory_Click(object sender, RoutedEventArgs e) { SetNavActive(btnNavHistory); HideAllViews(); HistoryView.Visibility = Visibility.Visible; LoadHistory(); }

        // ========== 登录 ==========
        private async void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Password.Trim();
            _serverUrl = txtServerUrl.Text.Trim().TrimEnd('/');

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            { lblError.Text = "请输入用户名和密码！"; return; }

            try
            {
                lblError.Text = "正在验证...";
                var content = new StringContent(JsonSerializer.Serialize(new { Username = username, Password = password }), Encoding.UTF8, "application/json");
                var resp = await _httpClient.PostAsync($"{_serverUrl}/Account/ApiLogin", content);
                var result = JsonSerializer.Deserialize<LoginResult>(await resp.Content.ReadAsStringAsync());

                if (result == null || !result.Success) { lblError.Text = result?.Message ?? "登录失败。"; return; }
                _currentUserId = result.UserId;
                _currentUsername = result.Username ?? username;

                // SignalR
                _hubConnection = new HubConnectionBuilder()
                    .WithUrl($"{_serverUrl}/chathub", options => { options.Cookies = _cookieContainer; })
                    .Build();

                _hubConnection.On<int, string, string, int>("ReceivePrivateMessage", (sid, msg, time, type) =>
                    Dispatcher.Invoke(() =>
                    {
                        if (_chatTargetId == sid || sid == _currentUserId)
                            AddMessageToUI(sid == _currentUserId ? "我" : _chatTargetName, msg, time, sid == _currentUserId, type);
                    }));

                _hubConnection.On<int, string, string, string, int>("ReceiveGroupMessage", (sid, sname, msg, time, type) =>
                    Dispatcher.Invoke(() =>
                    {
                        if (_isGroupChat) AddMessageToUI(sname, msg, time, sid == _currentUserId, type);
                    }));

                _hubConnection.Reconnected += async _ => { Dispatcher.Invoke(() => { lblStatus.Text = "已重连"; }); await LoadChatFriends(); await LoadChatGroups(); };

                await _hubConnection.StartAsync();

                LoginPanel.Visibility = Visibility.Collapsed;
                MainPanel.Visibility = Visibility.Visible;
                lblCurrentUser.Text = $"用户: {_currentUsername}";
                lblStatus.Text = "已连接";
                BtnNavChat_Click(sender, e);
            }
            catch (Exception ex) { lblError.Text = $"连接失败: {ex.Message}"; }
        }

        // ========== 聊天模块 ==========
        private async Task LoadChatFriends()
        {
            try
            {
                var resp = await _httpClient.GetAsync($"{_serverUrl}/Friend/ApiFriends");
                var friends = JsonSerializer.Deserialize<List<ChatItem>>(await resp.Content.ReadAsStringAsync());
                lstChatFriends.ItemsSource = friends;
            }
            catch { }
        }

        private async Task LoadChatGroups()
        {
            try
            {
                var resp = await _httpClient.GetAsync($"{_serverUrl}/Group/ApiGroups");
                var groups = JsonSerializer.Deserialize<List<GroupItem>>(await resp.Content.ReadAsStringAsync());
                lstChatGroups.ItemsSource = groups;
            }
            catch { }
        }

        private void LstChatFriends_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lstChatFriends.SelectedItem is not ChatItem friend) return;
            _chatTargetId = friend.Id; _chatTargetName = friend.Username; _isGroupChat = false;
            lblChatTarget.Text = $"与 {friend.Username} 聊天中";
            lstChatGroups.SelectedItem = null;
            LoadPrivateHistory(friend.Id);
        }

        private void LstChatGroups_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lstChatGroups.SelectedItem is not GroupItem group) return;
            _chatTargetId = group.Id; _chatTargetName = group.GroupName; _isGroupChat = true;
            lblChatTarget.Text = $"群聊: {group.GroupName}";
            lstChatFriends.SelectedItem = null;
            LoadGroupHistory(group.Id);
            _hubConnection?.InvokeAsync("JoinGroup", group.Id.ToString());
        }

        private async void LoadPrivateHistory(int targetId)
        {
            pnlMessages.Children.Clear();
            try
            {
                var resp = await _httpClient.GetAsync($"{_serverUrl}/Chat/ApiHistory?targetId={targetId}");
                var json = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                var msgs = doc.RootElement.GetProperty("messages").Deserialize<List<MsgItem>>();
                if (msgs == null) return;
                foreach (var m in msgs)
                {
                    bool isMe = m.SenderId == _currentUserId;
                    AddMessageToUI(isMe ? "我" : _chatTargetName, m.Content, m.SendTime, isMe, m.Type);
                }
            }
            catch { }
        }

        private async void LoadGroupHistory(int groupId)
        {
            pnlMessages.Children.Clear();
            try
            {
                var resp = await _httpClient.GetAsync($"{_serverUrl}/Chat/ApiGroupHistory?groupId={groupId}");
                var json = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);
                var msgs = doc.RootElement.GetProperty("messages").Deserialize<List<MsgItem>>();
                var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(doc.RootElement.GetProperty("userDict").GetRawText());
                if (msgs == null) return;
                foreach (var m in msgs)
                {
                    bool isMe = m.SenderId == _currentUserId;
                    string name = isMe ? "我" : (dict?.GetValueOrDefault(m.SenderId.ToString()) ?? "未知");
                    AddMessageToUI(name, m.Content, m.SendTime, isMe, m.Type);
                }
            }
            catch { }
        }

        private void AddMessageToUI(string senderName, string content, string time, bool isMe, int msgType)
        {
            var border = new Border
            {
                Background = isMe ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#d1e7dd")) : Brushes.White,
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12),
                Margin = isMe ? new Thickness(60, 8, 10, 8) : new Thickness(10, 8, 60, 8),
                HorizontalAlignment = isMe ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                BorderBrush = Brushes.LightGray,
                BorderThickness = new Thickness(1),
                MaxWidth = 500
            };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = senderName, FontWeight = FontWeights.Bold, FontSize = 12, Foreground = Brushes.Gray, Margin = new Thickness(0, 0, 0, 4) });
            sp.Children.Add(new TextBlock { Text = content, FontSize = 15, TextWrapping = TextWrapping.Wrap });
            sp.Children.Add(new TextBlock { Text = time, FontSize = 11, Foreground = Brushes.DarkGray, Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Right });
            border.Child = sp;
            pnlMessages.Children.Add(border);
            scrollChat.ScrollToBottom();
        }

        private async void BtnSend_Click(object sender, RoutedEventArgs e)
        {
            if (_hubConnection == null) return;
            string content = txtMessage.Text.Trim();
            if (string.IsNullOrEmpty(content)) return;

            if (_isGroupChat)
                await _hubConnection.InvokeAsync("SendGroupMessage", _chatTargetId.ToString(), content, 0);
            else
                await _hubConnection.InvokeAsync("SendPrivateMessage", _chatTargetId.ToString(), content, 0);
            txtMessage.Clear();
        }

        // ========== 好友管理模块 ==========
        private void SetFriendSubNav(Button active)
        {
            foreach (var btn in new[] { btnFriendList, btnFriendSearch, btnFriendRequests })
            {
                btn.Background = btn == active ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0d6efd")) : Brushes.Transparent;
                btn.Foreground = btn == active ? Brushes.White : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#333"));
            }
            FriendListView.Visibility = Visibility.Collapsed;
            FriendSearchView.Visibility = Visibility.Collapsed;
            FriendRequestsView.Visibility = Visibility.Collapsed;
        }

        private async void ShowFriendList() { SetFriendSubNav(btnFriendList); FriendListView.Visibility = Visibility.Visible; await LoadFriendManageList(); await LoadPendingCount(); }
        private void BtnFriendList_Click(object sender, RoutedEventArgs e) => ShowFriendList();
        private void BtnFriendSearch_Click(object sender, RoutedEventArgs e) { SetFriendSubNav(btnFriendSearch); FriendSearchView.Visibility = Visibility.Visible; }
        private async void BtnFriendRequests_Click(object sender, RoutedEventArgs e) { SetFriendSubNav(btnFriendRequests); FriendRequestsView.Visibility = Visibility.Visible; await LoadPendingRequests(); }

        private async Task LoadFriendManageList()
        {
            try
            {
                var resp = await _httpClient.GetAsync($"{_serverUrl}/Friend/ApiFriends");
                lstFriendManage.ItemsSource = JsonSerializer.Deserialize<List<ChatItem>>(await resp.Content.ReadAsStringAsync());
            }
            catch { }
        }

        private async Task LoadPendingCount()
        {
            try
            {
                var resp = await _httpClient.GetAsync($"{_serverUrl}/Friend/ApiPendingRequests");
                var list = JsonSerializer.Deserialize<List<PendingItem>>(await resp.Content.ReadAsStringAsync());
                lblPendingBadge.Text = list?.Count > 0 ? $"({list.Count}条待处理)" : "";
            }
            catch { }
        }

        private async Task LoadPendingRequests()
        {
            try
            {
                var resp = await _httpClient.GetAsync($"{_serverUrl}/Friend/ApiPendingRequests");
                lstPendingRequests.ItemsSource = JsonSerializer.Deserialize<List<PendingItem>>(await resp.Content.ReadAsStringAsync());
            }
            catch { }
        }

        private async void BtnSearchUser_Click(object sender, RoutedEventArgs e)
        {
            string kw = txtSearchKeyword.Text.Trim();
            if (string.IsNullOrEmpty(kw)) return;
            try
            {
                var resp = await _httpClient.GetAsync($"{_serverUrl}/Friend/ApiSearch?keyword={Uri.EscapeDataString(kw)}");
                lstSearchResults.ItemsSource = JsonSerializer.Deserialize<List<ChatItem>>(await resp.Content.ReadAsStringAsync());
            }
            catch { }
        }

        private async void BtnAddFriend_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            int targetId = (int)btn.Tag;
            try
            {
                var body = new StringContent(JsonSerializer.Serialize(new { targetUserId = targetId }), Encoding.UTF8, "application/json");
                var resp = await _httpClient.PostAsync($"{_serverUrl}/Friend/ApiAddFriend", body);
                var r = JsonSerializer.Deserialize<ApiResult>(await resp.Content.ReadAsStringAsync());
                MessageBox.Show(r?.Message ?? "", "提示");
            }
            catch { }
        }

        private async void BtnAcceptRequest_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            int id = (int)btn.Tag;
            try
            {
                var body = new StringContent(JsonSerializer.Serialize(new { requestId = id }), Encoding.UTF8, "application/json");
                var resp = await _httpClient.PostAsync($"{_serverUrl}/Friend/ApiAccept", body);
                var r = JsonSerializer.Deserialize<ApiResult>(await resp.Content.ReadAsStringAsync());
                if (r?.Success == true) { await LoadPendingRequests(); await LoadPendingCount(); await LoadFriendManageList(); await LoadChatFriends(); }
            }
            catch { }
        }

        private async void BtnRejectRequest_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            int id = (int)btn.Tag;
            try
            {
                var body = new StringContent(JsonSerializer.Serialize(new { requestId = id }), Encoding.UTF8, "application/json");
                var resp = await _httpClient.PostAsync($"{_serverUrl}/Friend/ApiReject", body);
                var r = JsonSerializer.Deserialize<ApiResult>(await resp.Content.ReadAsStringAsync());
                if (r?.Success == true) { await LoadPendingRequests(); await LoadPendingCount(); }
            }
            catch { }
        }

        private async void BtnRemoveFriend_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            int friendId = (int)btn.Tag;
            try
            {
                var body = new StringContent(JsonSerializer.Serialize(new { friendId }), Encoding.UTF8, "application/json");
                var resp = await _httpClient.PostAsync($"{_serverUrl}/Friend/ApiRemoveFriend", body);
                var r = JsonSerializer.Deserialize<ApiResult>(await resp.Content.ReadAsStringAsync());
                if (r?.Success == true) { await LoadFriendManageList(); await LoadChatFriends(); }
            }
            catch { }
        }

        // ========== 群组模块 ==========
        private async void LoadGroups()
        {
            try
            {
                var resp = await _httpClient.GetAsync($"{_serverUrl}/Group/ApiGroups");
                lstGroups.ItemsSource = JsonSerializer.Deserialize<List<GroupItem>>(await resp.Content.ReadAsStringAsync());
            }
            catch { }
        }

        private async void BtnCreateGroup_Click(object sender, RoutedEventArgs e)
        {
            if (CreateGroupPanel.Visibility == Visibility.Visible) { CreateGroupPanel.Visibility = Visibility.Collapsed; return; }
            try
            {
                var resp = await _httpClient.GetAsync($"{_serverUrl}/Friend/ApiFriends");
                lstCreateGroupFriends.ItemsSource = JsonSerializer.Deserialize<List<ChatItem>>(await resp.Content.ReadAsStringAsync());
            }
            catch { }
            CreateGroupPanel.Visibility = Visibility.Visible;
        }

        private void BtnCancelCreateGroup_Click(object sender, RoutedEventArgs e) { CreateGroupPanel.Visibility = Visibility.Collapsed; }

        private async void BtnConfirmCreateGroup_Click(object sender, RoutedEventArgs e)
        {
            string name = txtGroupName.Text.Trim();
            if (string.IsNullOrWhiteSpace(name)) { MessageBox.Show("请输入群组名称。"); return; }
            var selectedIds = lstCreateGroupFriends.SelectedItems.Cast<ChatItem>().Select(f => f.Id).ToList();
            try
            {
                var body = new StringContent(JsonSerializer.Serialize(new { groupName = name, selectedFriendIds = selectedIds }), Encoding.UTF8, "application/json");
                var resp = await _httpClient.PostAsync($"{_serverUrl}/Group/ApiCreateGroup", body);
                var r = JsonSerializer.Deserialize<ApiResult>(await resp.Content.ReadAsStringAsync());
                MessageBox.Show(r?.Message ?? "", "提示");
                if (r?.Success == true)
                {
                    CreateGroupPanel.Visibility = Visibility.Collapsed;
                    txtGroupName.Clear();
                    LoadGroups();
                }
            }
            catch { }
        }

        private void BtnEnterGroupChat_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            int groupId = (int)btn.Tag;
            BtnNavChat_Click(sender, e);
            // 选中群组
            foreach (var item in lstChatGroups.Items)
            {
                if (item is GroupItem g && g.Id == groupId) { lstChatGroups.SelectedItem = item; break; }
            }
        }

        // ========== 历史记录模块 ==========
        private async void LoadHistory(string? keyword = null)
        {
            try
            {
                string url = $"{_serverUrl}/History/ApiHistory";
                if (!string.IsNullOrWhiteSpace(keyword)) url += $"?keyword={Uri.EscapeDataString(keyword)}";
                var resp = await _httpClient.GetAsync(url);
                var json = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);

                var msgs = doc.RootElement.GetProperty("messages").Deserialize<List<MsgItem>>();
                var userDict = JsonSerializer.Deserialize<Dictionary<string, string>>(doc.RootElement.GetProperty("userDict").GetRawText());
                var groupDict = JsonSerializer.Deserialize<Dictionary<string, string>>(doc.RootElement.GetProperty("groupDict").GetRawText());
                int curId = doc.RootElement.GetProperty("currentUserId").GetInt32();

                var items = msgs?.Select(m =>
                {
                    string senderName = userDict?.GetValueOrDefault(m.SenderId.ToString()) ?? "未知";
                    string targetDesc = "";
                    // Determine target description from the message context
                    if (userDict != null && m.SenderId != curId) targetDesc = $"→ {senderName}";
                    return new HistoryItem
                    {
                        Id = m.Id, SenderId = m.SenderId, Content = m.Content,
                        SendTime = m.SendTime, Type = m.Type, SenderName = senderName, TargetDesc = targetDesc
                    };
                }).ToList();

                lstHistory.ItemsSource = items;
            }
            catch { }
        }

        private void BtnSearchHistory_Click(object sender, RoutedEventArgs e) => LoadHistory(txtHistoryKeyword.Text.Trim());

        private async void BtnDeleteHistory_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            int id = (int)btn.Tag;
            try
            {
                var body = new StringContent(JsonSerializer.Serialize(new { id }), Encoding.UTF8, "application/json");
                var resp = await _httpClient.PostAsync($"{_serverUrl}/History/ApiDeleteMessage", body);
                var r = JsonSerializer.Deserialize<ApiResult>(await resp.Content.ReadAsStringAsync());
                if (r?.Success == true) LoadHistory(txtHistoryKeyword.Text.Trim());
            }
            catch { }
        }
    }
}
