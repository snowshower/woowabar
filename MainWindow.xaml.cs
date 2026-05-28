using System;
using System.Diagnostics; // 브라우저 열기(Process)를 위해 필요합니다.
using System.Windows;
using System.Windows.Controls;
using Forms = System.Windows.Forms;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Calendar.v3;
using Google.Apis.Services;
using System.IO;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Collections.ObjectModel;
using System.Text.Json;

namespace WoowaBar
{
    public partial class MainWindow : Window
    {
        private Forms.NotifyIcon? notifyIcon;

        public MainWindow()
        {
            InitializeComponent();
            SetupTrayIcon();

            LoadCalendarEvents();
            LoadMyBookmarks();
        }

        private void SetupTrayIcon()
        {
            notifyIcon = new Forms.NotifyIcon();

            try
            {
                // 빌드 작업을 'Resource'로 설정한 .ico 파일을 WPF의 Pack URI 경로로 읽어옵니다.
                var iconUri = new Uri("pack://application:,,,/CommonPlanet.ico");
                var streamInfo = System.Windows.Application.GetResourceStream(iconUri);

                if (streamInfo != null)
                {
                    // 읽어온 스트림을 이용해 트레이 아이콘에 적용합니다.
                    notifyIcon.Icon = new System.Drawing.Icon(streamInfo.Stream);
                }
                else
                {
                    notifyIcon.Icon = System.Drawing.SystemIcons.Application;
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"아이콘 로드 실패 원인: {ex.Message}");

                // 혹시 파일 경로가 잘못되었거나 오류가 발생하면 시스템 기본 아이콘으로 대체합니다.
                notifyIcon.Icon = System.Drawing.SystemIcons.Application;
            }

            notifyIcon.Text = "WoowaBar";
            notifyIcon.Visible = true;

            // 좌클릭 이벤트 연결
            notifyIcon.MouseClick += NotifyIcon_MouseClick;
        }

        // 트레이 아이콘을 클릭했을 때 실행됨
        private void NotifyIcon_MouseClick(object? sender, Forms.MouseEventArgs e)
        {
            // 우클릭 말고 좌클릭일 때만 창을 보여줌
            if (e.Button == Forms.MouseButtons.Left)
            {
                if (this.Visibility == Visibility.Visible)
                {
                    this.Hide(); // 이미 켜져있으면 숨김
                }
                else
                {
                    // 윈도우 우측 하단(작업 표시줄 위)으로 창 위치 계산
                    var desktopWorkingArea = SystemParameters.WorkArea;
                    this.Left = desktopWorkingArea.Right - this.Width - 10; // 우측 여백 10
                    this.Top = desktopWorkingArea.Bottom - this.Height - 10; // 하단 여백 10

                    this.Show();
                    this.Activate(); // 창이 최상단으로 올라오게 포커스 줌
                }
            }
        }

        // 창 바깥을 클릭해서 포커스를 잃었을 때 (Deactivated) 창을 숨김
        private void Window_Deactivated(object sender, EventArgs e)
        {
            this.Hide();
        }

        // 북마크 버튼을 클릭했을 때 실행됨
        private void Bookmark_Click(object sender, RoutedEventArgs e)
        {
            // 클릭된 버튼을 가져옴
            if (sender is System.Windows.Controls.Button clickedButton)
            {
                // XAML에서 Tag 속성에 적어둔 URL 주소를 가져옴
                string targetUrl = clickedButton.Tag.ToString() ?? "";

                if (!string.IsNullOrEmpty(targetUrl))
                {
                    // 기본 웹 브라우저로 URL 열기
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = targetUrl,
                        UseShellExecute = true
                    });
                }
            }

            // 링크를 연 후 창을 숨김
            this.Hide();
        }

        private void OnExitClicked(object sender, RoutedEventArgs e)
        {
            if (notifyIcon != null)
            {
                notifyIcon.Visible = false;
                notifyIcon.Dispose();
            }

            System.Windows.Application.Current.Shutdown();
        }
        public class CalendarEvent
        {
            public string Day { get; set; }
            public string Month { get; set; }
            public string Title { get; set; }
            public string Time { get; set; }
        }

        // 창이 처음 열릴 때 일정을 불러옵니다.
        private async void LoadCalendarEvents()
        {
            try
            {
                UserCredential credential;
                string[] Scopes = { CalendarService.Scope.CalendarReadonly };

                // credentials.json 파일을 읽어서 구글 로그인 인증을 진행합니다.
                using (var stream = new FileStream("credentials.json", FileMode.Open, FileAccess.Read))
                {
                    credential = await GoogleWebAuthorizationBroker.AuthorizeAsync(
                        GoogleClientSecrets.FromStream(stream).Secrets,
                        Scopes, "user", CancellationToken.None);
                }

                // 캘린더 서비스 객체 생성
                var service = new CalendarService(new BaseClientService.Initializer()
                {
                    HttpClientInitializer = credential,
                    ApplicationName = "WoowaBar"
                });

                // 오늘부터 내일 자정까지의 일정을 검색하는 조건 생성
                EventsResource.ListRequest request = service.Events.List("primary");
                request.TimeMin = DateTime.Today;
                request.TimeMax = DateTime.Today.AddDays(2).AddTicks(-1);
                request.ShowDeleted = false;
                request.SingleEvents = true;
                request.OrderBy = EventsResource.ListRequest.OrderByEnum.StartTime;

                // 구글 서버에 요청하여 일정 가져오기
                var events = await request.ExecuteAsync();
                var eventList = new List<CalendarEvent>();

                if (events.Items != null && events.Items.Count > 0)
                {
                    foreach (var eventItem in events.Items)
                    {
                        DateTime start = eventItem.Start.DateTime ?? DateTime.Parse(eventItem.Start.Date);

                        eventList.Add(new CalendarEvent
                        {
                            Day = start.ToString("dd"),
                            Month = start.ToString("MMM"), // May 등으로 표시됨
                            Title = eventItem.Summary,
                            Time = start.ToString("h:mm tt") // 2:00 PM 형태로 표시됨
                        });
                    }
                }

                // 화면(ItemsControl)에 데이터 바인딩
                CalendarItems.ItemsSource = eventList;
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show("캘린더를 불러오는 중 오류가 발생했습니다: " + ex.Message);
            }
        }
        private void RefreshCalendar_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            LoadCalendarEvents();
        }

        public class CustomBookmark
        {
            public string Title { get; set; }
            public string Url { get; set; }
        }

        // 개인 북마크 목록을 담을 리스트 (화면과 실시간 연동되는 ObservableCollection을 사용합니다)
        private ObservableCollection<CustomBookmark> _myBookmarks = new ObservableCollection<CustomBookmark>();
        private readonly string _bookmarkFilePath = "my_bookmarks.json";

        // (1) 앱 시작 시 저장된 북마크 불러오기
        private void LoadMyBookmarks()
        {
            try
            {
                if (File.Exists(_bookmarkFilePath))
                {
                    string json = File.ReadAllText(_bookmarkFilePath);
                    var loadedList = JsonSerializer.Deserialize<List<CustomBookmark>>(json);
                    if (loadedList != null)
                    {
                        _myBookmarks = new ObservableCollection<CustomBookmark>(loadedList);
                    }
                }
                // XAML의 리스트 UI와 연결
                CustomBookmarkItems.ItemsSource = _myBookmarks;
            }
            catch (Exception)
            {
                // 파일이 깨졌거나 없으면 무시합니다.
            }
        }

        // (2) 북마크가 추가될 때 파일로 저장하기
        private void SaveMyBookmarks()
        {
            string json = JsonSerializer.Serialize(_myBookmarks);
            File.WriteAllText(_bookmarkFilePath, json);
        }

        // (3) XAML에서 '+' 버튼을 눌렀을 때 입력창 열고 닫기
        private void ToggleAddBookmark_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (AddBookmarkPanel.Visibility == Visibility.Visible)
            {
                AddBookmarkPanel.Visibility = Visibility.Collapsed; // 숨기기
            }
            else
            {
                AddBookmarkPanel.Visibility = Visibility.Visible;   // 보여주기
            }
        }

        // (4) XAML에서 '추가하기' 버튼을 눌렀을 때 실행
        private void AddBookmark_Click(object sender, RoutedEventArgs e)
        {
            string title = NewBookmarkTitle.Text.Trim();
            string url = NewBookmarkUrl.Text.Trim();

            // 빈칸이 아닐 때만 추가
            if (!string.IsNullOrEmpty(title) && !string.IsNullOrEmpty(url))
            {
                // URL에 http가 빠져있으면 브라우저가 열리지 않으므로 자동으로 붙여줌
                if (!url.StartsWith("http://") && !url.StartsWith("https://"))
                {
                    url = "https://" + url;
                }

                // 리스트에 추가하고 파일로 저장
                _myBookmarks.Add(new CustomBookmark { Title = title, Url = url });
                SaveMyBookmarks();

                // 추가 후 입력창 깔끔하게 비우고 숨기기
                NewBookmarkTitle.Text = "";
                NewBookmarkUrl.Text = "";
                AddBookmarkPanel.Visibility = Visibility.Collapsed;
            }
        }
        // 북마크 추가 취소 버튼 로직
        private void CancelBookmark_Click(object sender, RoutedEventArgs e)
        {
            // 입력창을 깔끔하게 비우고 패널을 다시 숨깁니다.
            NewBookmarkTitle.Text = "";
            NewBookmarkUrl.Text = "";
            AddBookmarkPanel.Visibility = Visibility.Collapsed;
        }

        // 북마크 삭제(✕) 버튼 로직
        private void DeleteBookmark_Click(object sender, RoutedEventArgs e)
        {
            // 클릭된 '삭제' 버튼을 찾고, 그 버튼과 연결된 데이터(CustomBookmark)를 빼옵니다.
            if (sender is System.Windows.Controls.Button deleteButton && deleteButton.DataContext is CustomBookmark itemToDelete)
            {
                // 리스트에서 해당 북마크를 지우고, 변경된 상태를 json 파일에 바로 덮어씁니다.
                _myBookmarks.Remove(itemToDelete);
                SaveMyBookmarks();
            }
        }
    }
}