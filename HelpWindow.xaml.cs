using System;
using System.Diagnostics;
using System.Windows;
using System.Net.Mail;
using System.IO;

namespace StealthNote
{
    /// <summary>
    /// Interaction logic for HelpWindow.xaml
    /// Provides help content and issue reporting functionality
    /// </summary>
    public partial class HelpWindow : Window
    {
        private readonly MainWindow _parentWindow;

        public HelpWindow(MainWindow parentWindow)
        {
            InitializeComponent();
            _parentWindow = parentWindow;
            
            // Apply stealth mode to help window if parent is in stealth mode
            if (_parentWindow?.IsStealthModeEnabled == true)
            {
                try
                {
                    var windowHelper = new System.Windows.Interop.WindowInteropHelper(this);
                    Loaded += (s, e) =>
                    {
                        var hwnd = windowHelper.Handle;
                        if (hwnd != IntPtr.Zero)
                        {
                            NativeMethods.SetWindowDisplayAffinity(hwnd, NativeMethods.WDA_EXCLUDEFROMCAPTURE);
                        }
                    };
                }
                catch (Exception ex)
                {
                    LogEvent($"Error applying stealth mode to help window: {ex.Message}");
                }
            }
        }

        private void HelpCloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void SubmitIssueButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var issueDescription = IssueDescriptionTextBox.Text?.Trim();
                if (string.IsNullOrEmpty(issueDescription))
                {
                    MessageBox.Show("Please enter an issue description before submitting.", 
                        "StealthNote - Issue Report", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var userEmail = UserEmailTextBox.Text?.Trim();
                var includeSystemDetails = IncludeSystemDetailsCheckBox.IsChecked == true;

                // Prepare email content
                var emailBody = PrepareEmailBody(issueDescription, userEmail, includeSystemDetails);
                var subject = "StealthNote Issue Report";
                var recipient = "dev.ckshetty@gmail.com";

                // Launch default email client
                var mailtoUri = $"mailto:{recipient}?subject={Uri.EscapeDataString(subject)}&body={Uri.EscapeDataString(emailBody)}";
                
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = mailtoUri,
                        UseShellExecute = true
                    });
                    
                    LogEvent("Email client launched for issue reporting");
                    MessageBox.Show("Your default email client has been opened with a pre-filled issue report. Please review and send the email.",
                        "StealthNote - Issue Report", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    LogEvent($"Error launching email client: {ex.Message}");
                    
                    // Fallback: Show the email content in a message box
                    var fallbackMessage = $"Unable to launch email client. Please manually send an email to:\n\n" +
                                        $"To: {recipient}\n" +
                                        $"Subject: {subject}\n\n" +
                                        $"Body:\n{emailBody}";
                    
                    MessageBox.Show(fallbackMessage, "StealthNote - Issue Report", 
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                LogEvent($"Error in issue submission: {ex.Message}");
                MessageBox.Show($"Error preparing issue report: {ex.Message}", 
                    "StealthNote - Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void GitHubIssuesButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "https://github.com/CKShetty4/StealthNote/issues",
                    UseShellExecute = true
                });
                LogEvent("GitHub issues page opened");
            }
            catch (Exception ex)
            {
                LogEvent($"Error opening GitHub issues: {ex.Message}");
                MessageBox.Show("Unable to open GitHub issues page. Please visit: https://github.com/CKShetty4/StealthNote/issues",
                    "StealthNote - Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private string PrepareEmailBody(string issueDescription, string? userEmail, bool includeSystemDetails)
        {
            var body = $"Issue Description:\n{issueDescription}\n\n";

            if (!string.IsNullOrEmpty(userEmail))
            {
                body += $"Contact Email: {userEmail}\n\n";
            }

            if (includeSystemDetails)
            {
                body += "System Details:\n";
                body += $"- Windows Version: {Environment.OSVersion}\n";
                body += $"- .NET Version: {Environment.Version}\n";
                body += $"- StealthNote Version: 1.1.0\n";
                body += $"- Machine Name: {Environment.MachineName}\n";
                body += $"- Processor Count: {Environment.ProcessorCount}\n";
                body += $"- Working Set: {Environment.WorkingSet / 1024 / 1024} MB\n";
                body += $"- Report Date: {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n\n";
            }

            // Add recent log entries if available
            try
            {
                var logPath = GetLogFilePath();
                if (File.Exists(logPath))
                {
                    var logLines = File.ReadAllLines(logPath);
                    var recentLogs = logLines.Length > 10 ? 
                        logLines[(logLines.Length - 10)..] : logLines;
                    
                    if (recentLogs.Length > 0)
                    {
                        body += "Recent Log Entries:\n";
                        foreach (var line in recentLogs)
                        {
                            body += $"{line}\n";
                        }
                        body += "\n";
                    }
                }
            }
            catch (Exception ex)
            {
                body += $"Error retrieving log entries: {ex.Message}\n\n";
            }

            body += "---\n";
            body += "This issue report was generated by StealthNote Help system.\n";
            body += "Please provide additional context or steps to reproduce the issue if applicable.";

            return body;
        }

        private string GetLogFilePath()
        {
            var appDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StealthNote");
            return Path.Combine(appDataPath, "logs.txt");
        }

        private void LogEvent(string message)
        {
            try
            {
                var logPath = GetLogFilePath();
                var logEntry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}: [HELP] {message}";
                Directory.CreateDirectory(Path.GetDirectoryName(logPath) ?? "");
                File.AppendAllText(logPath, logEntry + Environment.NewLine);
            }
            catch
            {
                // Ignore logging errors in help window
            }
        }
    }

    /// <summary>
    /// Windows API methods for stealth mode support
    /// </summary>
    internal static class NativeMethods
    {
        [System.Runtime.InteropServices.DllImport("user32.dll", SetLastError = true)]
        internal static extern int SetWindowDisplayAffinity(IntPtr hwnd, uint dwAffinity);

        internal const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;
    }
}