using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace WindowsDynamicIsland
{
    public class NotificationEventArgs : EventArgs
    {
        public string AppName { get; }
        public string Message { get; }

        public NotificationEventArgs(string appName, string message)
        {
            AppName = appName;
            Message = message;
        }
    }

    public class NotificationListenerManager
    {
        private UserNotificationListener? _listener;
        private bool _isListening;
        private uint _lastNotificationId = 0;

        public event EventHandler<NotificationEventArgs>? NotificationReceived;

        public async Task InitializeAsync()
        {
            if (_isListening) return;

            try
            {
                _listener = UserNotificationListener.Current;
                if (_listener == null) return;

                var accessStatus = _listener.GetAccessStatus();
                if (accessStatus == UserNotificationListenerAccessStatus.Unspecified)
                {
                    accessStatus = await _listener.RequestAccessAsync();
                }

                if (accessStatus == UserNotificationListenerAccessStatus.Allowed)
                {
                    _listener.NotificationChanged += Listener_NotificationChanged;
                    _isListening = true;
                    Debug.WriteLine("NotificationListenerManager: Successfully registered listener.");
                }
                else
                {
                    Debug.WriteLine($"NotificationListenerManager: Access not allowed ({accessStatus}).");
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"NotificationListenerManager Init Exception: {ex.Message}");
            }
        }

        private void Listener_NotificationChanged(UserNotificationListener sender, UserNotificationChangedEventArgs args)
        {
            if (args.ChangeKind != UserNotificationChangedKind.Added) return;

            try
            {
                var notif = sender.GetNotification(args.UserNotificationId);
                if (notif == null || notif.Id == _lastNotificationId) return;
                _lastNotificationId = notif.Id;

                string appName = notif.AppInfo?.DisplayInfo?.DisplayName ?? "Windows Notification";
                string title = "";
                string body = "";

                var toastBinding = notif.Notification?.Visual?.GetBinding(KnownNotificationBindings.ToastGeneric);
                if (toastBinding != null)
                {
                    var textElements = toastBinding.GetTextElements();
                    int idx = 0;
                    foreach (var elem in textElements)
                    {
                        if (string.IsNullOrWhiteSpace(elem.Text)) continue;
                        if (idx == 0) title = elem.Text.Trim();
                        else if (idx == 1) body = elem.Text.Trim();
                        else body += " " + elem.Text.Trim();
                        idx++;
                    }
                }

                string fullMessage = "";
                if (!string.IsNullOrWhiteSpace(title) && !string.IsNullOrWhiteSpace(body))
                {
                    fullMessage = $"{title}: {body}";
                }
                else if (!string.IsNullOrWhiteSpace(title))
                {
                    fullMessage = title;
                }
                else if (!string.IsNullOrWhiteSpace(body))
                {
                    fullMessage = body;
                }

                if (!string.IsNullOrWhiteSpace(fullMessage))
                {
                    NotificationReceived?.Invoke(this, new NotificationEventArgs(appName, fullMessage));
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"NotificationListenerManager change error: {ex.Message}");
            }
        }
    }
}

