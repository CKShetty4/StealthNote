using System.Configuration;
using System.Data;
using System.Windows;
using System.Threading;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.IO;

namespace StealthNote
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// App handles single instance management and theme switching with enhanced error handling
    /// </summary>
    public partial class App : Application
    {
        // Mutex for single instance management
        private static Mutex? _mutex = null;
        private const string MutexName = "StealthNote_SingleInstance";
        private string _logFilePath = string.Empty;

        // Windows API imports for hotkey simulation
        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        private const int VK_LCONTROL = 0xA2;
        private const int VK_LSHIFT = 0xA0;
        private const int VK_H = 0x48;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        protected override void OnStartup(StartupEventArgs e)
        {
            try
            {
                // Initialize logging early
                InitializeLogging();
                
                // Set up global exception handlers
                SetupGlobalExceptionHandling();
                
                LogEvent("Application startup initiated");
                
                // Check for single instance
                bool createdNew;
                _mutex = new Mutex(true, MutexName, out createdNew);

                if (!createdNew)
                {
                    LogEvent("Another instance detected, attempting to activate existing instance");
                    // Another instance is already running
                    // Simulate Ctrl+Shift+H to show existing instance
                    SimulateShowHotkey();
                    
                    // Exit this instance
                    Current.Shutdown();
                    return;
                }

                // Set up theme management
                InitializeThemeSystem();
                
                LogEvent("Application startup completed successfully");

                base.OnStartup(e);
            }
            catch (Exception ex)
            {
                LogEvent($"Critical error during startup: {ex.Message}\nStackTrace: {ex.StackTrace}");
                MessageBox.Show($"Failed to start StealthNote: {ex.Message}", "StealthNote - Startup Error", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
                Current.Shutdown(1);
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            try
            {
                LogEvent("Application shutdown initiated");
                
                // Release the mutex
                _mutex?.ReleaseMutex();
                _mutex?.Dispose();
                
                LogEvent("Application shutdown completed");
            }
            catch (Exception ex)
            {
                LogEvent($"Error during shutdown: {ex.Message}");
            }
            
            base.OnExit(e);
        }

        /// <summary>
        /// Initialize logging system
        /// </summary>
        private void InitializeLogging()
        {
            try
            {
                var appDataPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StealthNote");
                Directory.CreateDirectory(appDataPath);
                _logFilePath = Path.Combine(appDataPath, "logs.txt");
            }
            catch
            {
                // If we can't set up logging, continue without it
                _logFilePath = string.Empty;
            }
        }

        /// <summary>
        /// Set up global exception handling
        /// </summary>
        private void SetupGlobalExceptionHandling()
        {
            // Handle unhandled exceptions on the UI thread
            DispatcherUnhandledException += (s, e) =>
            {
                LogEvent($"Unhandled UI thread exception: {e.Exception.Message}\nStackTrace: {e.Exception.StackTrace}");
                
                // Try to recover gracefully
                e.Handled = true;
                
                MessageBox.Show($"An unexpected error occurred: {e.Exception.Message}\n\nThe application will continue running.", 
                    "StealthNote - Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            };

            // Handle unhandled exceptions on background threads
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                var ex = (Exception)e.ExceptionObject;
                LogEvent($"Unhandled domain exception: {ex.Message}\nStackTrace: {ex.StackTrace}");
                
                if (e.IsTerminating)
                {
                    LogEvent("Application terminating due to unhandled exception");
                }
            };
        }

        /// <summary>
        /// Initialize theme system and detect system theme preference
        /// </summary>
        private void InitializeThemeSystem()
        {
            try
            {
                // Try to detect system theme preference
                var systemTheme = GetSystemTheme();
                ApplyTheme(systemTheme);
                LogEvent($"Theme system initialized with {systemTheme} theme");
            }
            catch (Exception ex)
            {
                LogEvent($"Error initializing theme system: {ex.Message}");
                // Fallback to dark theme if system detection fails
                ApplyTheme(ThemeMode.Dark);
            }
        }

        /// <summary>
        /// Get current system theme preference
        /// </summary>
        /// <returns>System theme mode</returns>
        private ThemeMode GetSystemTheme()
        {
            try
            {
                // Check Windows registry for light/dark theme preference
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key?.GetValue("AppsUseLightTheme") is int value)
                    {
                        return value == 0 ? ThemeMode.Dark : ThemeMode.Bright;
                    }
                }
            }
            catch (Exception ex)
            {
                LogEvent($"Error reading system theme: {ex.Message}");
            }

            return ThemeMode.Dark; // Default fallback
        }

        /// <summary>
        /// Apply the specified theme to the application with error handling
        /// </summary>
        /// <param name="theme">Theme to apply</param>
        public void ApplyTheme(ThemeMode theme)
        {
            try
            {
                var resources = Current.Resources;
                resources.MergedDictionaries.Clear();

                // Add appropriate theme with fallback handling
                string themePath = theme switch
                {
                    ThemeMode.Dark => "Themes/DarkTheme.xaml",
                    ThemeMode.Bright => "Themes/BrightTheme.xaml",
                    ThemeMode.System => GetSystemTheme() == ThemeMode.Dark ? "Themes/DarkTheme.xaml" : "Themes/BrightTheme.xaml",
                    _ => "Themes/DarkTheme.xaml"
                };

                try
                {
                    resources.MergedDictionaries.Add(new ResourceDictionary 
                    { 
                        Source = new Uri(themePath, UriKind.Relative) 
                    });
                    LogEvent($"Successfully applied theme: {theme} (path: {themePath})");
                }
                catch (Exception ex)
                {
                    LogEvent($"Error loading theme {themePath}: {ex.Message}, falling back to dark theme");
                    // Fallback to dark theme
                    resources.MergedDictionaries.Add(new ResourceDictionary 
                    { 
                        Source = new Uri("Themes/DarkTheme.xaml", UriKind.Relative) 
                    });
                }
            }
            catch (Exception ex)
            {
                LogEvent($"Critical error applying theme: {ex.Message}");
            }
        }

        /// <summary>
        /// Simulate Ctrl+Shift+H keypress to show existing instance
        /// </summary>
        private void SimulateShowHotkey()
        {
            try
            {
                LogEvent("Simulating hotkey to activate existing instance");
                
                // Press Ctrl+Shift+H
                keybd_event(VK_LCONTROL, 0, 0, UIntPtr.Zero);
                keybd_event(VK_LSHIFT, 0, 0, UIntPtr.Zero);
                keybd_event(VK_H, 0, 0, UIntPtr.Zero);

                // Release keys
                keybd_event(VK_H, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                keybd_event(VK_LSHIFT, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                keybd_event(VK_LCONTROL, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            }
            catch (Exception ex)
            {
                LogEvent($"Error simulating hotkey: {ex.Message}");
            }
        }

        /// <summary>
        /// Log application events with error handling
        /// </summary>
        private void LogEvent(string message)
        {
            try
            {
                if (!string.IsNullOrEmpty(_logFilePath))
                {
                    string logEntry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}: [APP] {message}";
                    File.AppendAllText(_logFilePath, logEntry + Environment.NewLine);
                }
            }
            catch
            {
                // Ignore logging errors to prevent cascading issues
            }
        }
    }

    /// <summary>
    /// Available theme modes for the application
    /// </summary>
    public enum ThemeMode
    {
        Dark,
        Bright,
        System
    }
}
