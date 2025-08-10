using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.IO;
using Newtonsoft.Json;
using System.Timers;
using IOPath = System.IO.Path;
using System.ComponentModel;

namespace StealthNote
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// Main window handles stealth mode, overlay behavior, hotkeys, and note management with enhanced reliability
    /// </summary>
    public partial class MainWindow : Window
    {
        #region Windows API Imports
        
        // For stealth mode (screen capture exclusion)
        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowDisplayAffinity(IntPtr hwnd, uint dwAffinity);
        
        // For hiding from Alt+Tab
        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        
        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        
        // For global hotkeys
        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        
        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        
        // For getting system metrics (for multi-monitor support)
        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);
        
        // Constants
        private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int HOTKEY_ID_SHOW_HIDE = 9000;
        private const int HOTKEY_ID_WINDOW_MODE = 9001;
        private const int HOTKEY_ID_STEALTH_MODE = 9002;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint VK_H = 0x48;
        private const uint VK_F = 0x46;
        private const uint VK_T = 0x54;
        private const int SM_CXSCREEN = 0;
        private const int SM_CYSCREEN = 1;
        
        #endregion
        
        #region Private Fields
        
        private bool _isStealthMode = true;
        private WindowMode _currentWindowMode = WindowMode.Simple;
        private ThemeMode _currentTheme = ThemeMode.Dark;
        private System.Timers.Timer _autoSaveTimer = null!; // Will be initialized in InitializeApplication
        private string _appDataPath = null!; // Will be initialized in InitializeApplication
        private string _noteFilePath = null!; // Will be initialized in InitializeApplication
        private string _configFilePath = null!; // Will be initialized in InitializeApplication
        private string _logFilePath = null!; // Will be initialized in InitializeApplication
        private Configuration _config = null!; // Will be initialized in LoadConfiguration
        private bool _isInitialized = false;
        private DateTime _lastSaveTime = DateTime.MinValue;
        private readonly object _saveLock = new object();
        
        #endregion
        
        #region Constructor and Initialization
        
        public MainWindow()
        {
            try
            {
                InitializeComponent();
                InitializeApplication();
            }
            catch (Exception ex)
            {
                LogEvent($"Critical error during MainWindow initialization: {ex.Message}\nStackTrace: {ex.StackTrace}");
                MessageBox.Show($"Failed to initialize StealthNote: {ex.Message}", "StealthNote - Initialization Error", 
                    MessageBoxButton.OK, MessageBoxImage.Error);
                throw;
            }
        }
        
        /// <summary>
        /// Initialize application settings, paths, and features with comprehensive error handling
        /// </summary>
        private void InitializeApplication()
        {
            try
            {
                LogEvent("Starting application initialization");
                
                // Set up file paths
                _appDataPath = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StealthNote");
                _noteFilePath = IOPath.Combine(_appDataPath, "note.txt");
                _configFilePath = IOPath.Combine(_appDataPath, "config.json");
                _logFilePath = IOPath.Combine(_appDataPath, "logs.txt");
                
                // Create directory if it doesn't exist
                Directory.CreateDirectory(_appDataPath);
                LogEvent($"Application data directory initialized: {_appDataPath}");
                
                // Load configuration
                LoadConfiguration();
                
                // Apply initial settings
                ApplyConfiguration();
                
                // Set up auto-save timer (5 seconds) with performance optimization
                _autoSaveTimer = new System.Timers.Timer(5000);
                _autoSaveTimer.Elapsed += AutoSaveTimer_Elapsed;
                _autoSaveTimer.AutoReset = true;
                _autoSaveTimer.SynchronizingObject = null; // Use thread pool for better performance
                
                // Load existing note
                LoadNote();
                
                _isInitialized = true;
                LogEvent("Application initialization completed successfully");
            }
            catch (Exception ex)
            {
                LogEvent($"Error during application initialization: {ex.Message}\nStackTrace: {ex.StackTrace}");
                throw;
            }
        }
        
        protected override void OnSourceInitialized(EventArgs e)
        {
            try
            {
                base.OnSourceInitialized(e);
                
                var windowInteropHelper = new WindowInteropHelper(this);
                var hwnd = windowInteropHelper.Handle;
                
                if (hwnd == IntPtr.Zero)
                {
                    LogEvent("Warning: Window handle is null, retrying...");
                    return;
                }
                
                // Enable stealth mode by default
                EnableStealthMode(hwnd);
                
                // Hide from Alt+Tab
                HideFromAltTab(hwnd);
                
                // Register global hotkeys with retry logic
                RegisterGlobalHotkeysWithRetry(hwnd);
                
                // Add hook for hotkey messages
                HwndSource source = HwndSource.FromHwnd(hwnd);
                source.AddHook(HwndHook);
                
                LogEvent("Window source initialization completed");
            }
            catch (Exception ex)
            {
                LogEvent($"Error during window source initialization: {ex.Message}");
                // Don't throw here as it would prevent the window from showing
            }
        }
        
        #endregion
        
        #region Configuration Management
        
        /// <summary>
        /// Load configuration from file or create default with enhanced error handling
        /// </summary>
        private void LoadConfiguration()
        {
            try
            {
                if (File.Exists(_configFilePath))
                {
                    string json = File.ReadAllText(_configFilePath);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        _config = JsonConvert.DeserializeObject<Configuration>(json) ?? new Configuration();
                        LogEvent("Configuration loaded successfully");
                    }
                    else
                    {
                        LogEvent("Configuration file is empty, creating default");
                        _config = new Configuration();
                    }
                }
                else
                {
                    LogEvent("Configuration file not found, creating default");
                    _config = new Configuration();
                }
                
                // Validate configuration values
                ValidateConfiguration();
                SaveConfiguration();
            }
            catch (Exception ex)
            {
                LogEvent($"Error loading configuration: {ex.Message}, using default configuration");
                _config = new Configuration();
                try
                {
                    SaveConfiguration();
                }
                catch (Exception saveEx)
                {
                    LogEvent($"Error saving default configuration: {saveEx.Message}");
                }
            }
        }
        
        /// <summary>
        /// Validate configuration values to ensure they are within acceptable ranges
        /// </summary>
        private void ValidateConfiguration()
        {
            // Ensure opacity is within valid range
            if (_config.StealthOpacity < 0.5 || _config.StealthOpacity > 1.0)
            {
                LogEvent($"Invalid opacity value {_config.StealthOpacity}, resetting to 0.7");
                _config.StealthOpacity = 0.7;
            }
            
            // Validate theme mode
            if (!Enum.IsDefined(typeof(ThemeMode), _config.UIMode))
            {
                LogEvent($"Invalid theme mode {_config.UIMode}, resetting to Dark");
                _config.UIMode = ThemeMode.Dark;
            }
            
            // Validate window mode
            if (!Enum.IsDefined(typeof(WindowMode), _config.WindowMode))
            {
                LogEvent($"Invalid window mode {_config.WindowMode}, resetting to Simple");
                _config.WindowMode = WindowMode.Simple;
            }
        }
        
        /// <summary>
        /// Save current configuration to file with error handling
        /// </summary>
        private void SaveConfiguration()
        {
            try
            {
                lock (_saveLock)
                {
                    string json = JsonConvert.SerializeObject(_config, Formatting.Indented);
                    File.WriteAllText(_configFilePath, json);
                    LogEvent("Configuration saved successfully");
                }
            }
            catch (Exception ex)
            {
                LogEvent($"Error saving configuration: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Apply configuration settings to the application with error handling
        /// </summary>
        private void ApplyConfiguration()
        {
            try
            {
                _currentTheme = _config.UIMode;
                _currentWindowMode = _config.WindowMode;
                
                // Apply opacity safely
                var targetOpacity = _isStealthMode ? _config.StealthOpacity : 1.0;
                if (targetOpacity >= 0.5 && targetOpacity <= 1.0)
                {
                    Opacity = targetOpacity;
                }
                
                // Apply window mode
                SetWindowMode(_currentWindowMode);
                
                // Set theme combo box (delay this to after UI is loaded)
                Loaded += (s, e) => {
                    try
                    {
                        var themeComboBox = FindName("ThemeModeComboBox") as ComboBox;
                        if (themeComboBox != null && (int)_currentTheme < themeComboBox.Items.Count)
                        {
                            themeComboBox.SelectedIndex = (int)_currentTheme;
                        }
                    }
                    catch (Exception ex)
                    {
                        LogEvent($"Error setting theme combo box: {ex.Message}");
                    }
                };
                
                // Update stealth mode UI and window mode icon (delay this to after UI is loaded)
                Loaded += (s, e) => {
                    try
                    {
                        UpdateStealthModeUI();
                        UpdateWindowModeIcon();
                    }
                    catch (Exception ex)
                    {
                        LogEvent($"Error updating UI elements: {ex.Message}");
                    }
                };
                
                LogEvent("Configuration applied successfully");
            }
            catch (Exception ex)
            {
                LogEvent($"Error applying configuration: {ex.Message}");
            }
        }
        
        #endregion
        
        #region Stealth Mode Implementation
        
        /// <summary>
        /// Enable stealth mode (exclude from screen capture) with error handling
        /// </summary>
        private void EnableStealthMode(IntPtr hwnd)
        {
            try
            {
                if (hwnd != IntPtr.Zero)
                {
                    int result = SetWindowDisplayAffinity(hwnd, WDA_EXCLUDEFROMCAPTURE);
                    _isStealthMode = true;
                    LogEvent($"Stealth mode enabled (result: {result})");
                }
                else
                {
                    LogEvent("Warning: Cannot enable stealth mode - invalid window handle");
                }
            }
            catch (Exception ex)
            {
                LogEvent($"Error enabling stealth mode: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Disable stealth mode with error handling
        /// </summary>
        private void DisableStealthMode(IntPtr hwnd)
        {
            try
            {
                if (hwnd != IntPtr.Zero)
                {
                    int result = SetWindowDisplayAffinity(hwnd, 0);
                    _isStealthMode = false;
                    LogEvent($"Stealth mode disabled (result: {result})");
                }
                else
                {
                    LogEvent("Warning: Cannot disable stealth mode - invalid window handle");
                }
            }
            catch (Exception ex)
            {
                LogEvent($"Error disabling stealth mode: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Hide window from Alt+Tab switcher with error handling
        /// </summary>
        private void HideFromAltTab(IntPtr hwnd)
        {
            try
            {
                if (hwnd != IntPtr.Zero)
                {
                    int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
                    exStyle |= WS_EX_TOOLWINDOW;
                    SetWindowLong(hwnd, GWL_EXSTYLE, exStyle);
                    LogEvent("Window hidden from Alt+Tab successfully");
                }
                else
                {
                    LogEvent("Warning: Cannot hide from Alt+Tab - invalid window handle");
                }
            }
            catch (Exception ex)
            {
                LogEvent($"Error hiding from Alt+Tab: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Update stealth mode UI indicators with error handling
        /// </summary>
        private void UpdateStealthModeUI()
        {
            try
            {
                var stealthLabel = FindName("StealthModeLabel") as Label;
                if (stealthLabel != null)
                {
                    stealthLabel.Visibility = _isStealthMode ? Visibility.Visible : Visibility.Collapsed;
                }
                
                // Update auto-save timer based on stealth mode
                if (_isStealthMode)
                {
                    _autoSaveTimer?.Stop();
                    LogEvent("Auto-save disabled (stealth mode)");
                }
                else
                {
                    _autoSaveTimer?.Start();
                    LogEvent("Auto-save enabled (normal mode)");
                }
            }
            catch (Exception ex)
            {
                LogEvent($"Error updating stealth mode UI: {ex.Message}");
            }
        }
        
        #endregion
        
        #region Global Hotkeys
        
        /// <summary>
        /// Register global hotkeys with retry logic for better reliability
        /// </summary>
        private void RegisterGlobalHotkeysWithRetry(IntPtr hwnd)
        {
            int maxRetries = 3;
            int retryCount = 0;
            
            while (retryCount < maxRetries)
            {
                try
                {
                    bool success = true;
                    
                    // Ctrl+Shift+H - Show/Hide Window
                    if (!RegisterHotKey(hwnd, HOTKEY_ID_SHOW_HIDE, MOD_CONTROL | MOD_SHIFT, VK_H))
                    {
                        LogEvent("Warning: Failed to register Show/Hide hotkey");
                        success = false;
                    }
                    
                    // Ctrl+Shift+F - Toggle Window Mode
                    if (!RegisterHotKey(hwnd, HOTKEY_ID_WINDOW_MODE, MOD_CONTROL | MOD_SHIFT, VK_F))
                    {
                        LogEvent("Warning: Failed to register Window Mode hotkey");
                        success = false;
                    }
                    
                    // Ctrl+Shift+T - Toggle Stealth Mode
                    if (!RegisterHotKey(hwnd, HOTKEY_ID_STEALTH_MODE, MOD_CONTROL | MOD_SHIFT, VK_T))
                    {
                        LogEvent("Warning: Failed to register Stealth Mode hotkey");
                        success = false;
                    }
                    
                    if (success)
                    {
                        LogEvent("All global hotkeys registered successfully");
                        return;
                    }
                    
                    retryCount++;
                    if (retryCount < maxRetries)
                    {
                        LogEvent($"Retrying hotkey registration (attempt {retryCount + 1}/{maxRetries})");
                        Thread.Sleep(1000); // Wait 1 second before retry
                    }
                }
                catch (Exception ex)
                {
                    LogEvent($"Error registering hotkeys (attempt {retryCount + 1}): {ex.Message}");
                    retryCount++;
                    if (retryCount < maxRetries)
                    {
                        Thread.Sleep(1000);
                    }
                }
            }
            
            LogEvent("Warning: Failed to register some or all hotkeys after all retry attempts");
        }
        
        /// <summary>
        /// Handle hotkey messages with enhanced error handling
        /// </summary>
        private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_HOTKEY = 0x0312;
            
            try
            {
                if (msg == WM_HOTKEY)
                {
                    int hotkeyId = wParam.ToInt32();
                    
                    switch (hotkeyId)
                    {
                        case HOTKEY_ID_SHOW_HIDE:
                            Dispatcher.BeginInvoke(() => ToggleWindowVisibility());
                            handled = true;
                            break;
                            
                        case HOTKEY_ID_WINDOW_MODE:
                            Dispatcher.BeginInvoke(() => CycleWindowMode());
                            handled = true;
                            break;
                            
                        case HOTKEY_ID_STEALTH_MODE:
                            Dispatcher.BeginInvoke(() => ToggleStealthMode());
                            handled = true;
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                LogEvent($"Error handling hotkey message: {ex.Message}");
            }
            
            return IntPtr.Zero;
        }
        
        #endregion
        
        #region Window Management
        
        /// <summary>
        /// Toggle window visibility with error handling
        /// </summary>
        private void ToggleWindowVisibility()
        {
            try
            {
                if (Visibility == Visibility.Visible)
                {
                    Hide();
                    LogEvent("Window hidden via hotkey");
                }
                else
                {
                    Show();
                    Activate();
                    LogEvent("Window shown via hotkey");
                }
            }
            catch (Exception ex)
            {
                LogEvent($"Error toggling window visibility: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Cycle through window modes with enhanced multi-monitor support
        /// </summary>
        private void CycleWindowMode()
        {
            try
            {
                _currentWindowMode = _currentWindowMode switch
                {
                    WindowMode.Compact => WindowMode.Simple,
                    WindowMode.Simple => WindowMode.FullScreen,
                    WindowMode.FullScreen => WindowMode.Compact,
                    _ => WindowMode.Simple
                };
                
                SetWindowMode(_currentWindowMode);
                _config.WindowMode = _currentWindowMode;
                SaveConfiguration();
                LogEvent($"Window mode changed to: {_currentWindowMode}");
            }
            catch (Exception ex)
            {
                LogEvent($"Error cycling window mode: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Set specific window mode with multi-monitor and high-DPI support
        /// </summary>
        private void SetWindowMode(WindowMode mode)
        {
            try
            {
                switch (mode)
                {
                    case WindowMode.Compact:
                        WindowState = WindowState.Normal;
                        ResizeMode = ResizeMode.NoResize;
                        Width = 400;
                        Height = 300;
                        break;
                        
                    case WindowMode.Simple:
                        WindowState = WindowState.Normal;
                        ResizeMode = ResizeMode.CanResize;
                        
                        // Get screen dimensions for better sizing
                        var screenWidth = SystemParameters.PrimaryScreenWidth;
                        var screenHeight = SystemParameters.PrimaryScreenHeight;
                        
                        Width = Math.Min(600, screenWidth * 0.8);
                        Height = Math.Min(400, screenHeight * 0.8);
                        MinWidth = 300;
                        MinHeight = 200;
                        MaxWidth = screenWidth * 0.8;
                        MaxHeight = screenHeight * 0.8;
                        break;
                        
                    case WindowMode.FullScreen:
                        WindowState = WindowState.Maximized;
                        ResizeMode = ResizeMode.NoResize;
                        break;
                }
                
                _currentWindowMode = mode;
                LogEvent($"Window mode set to: {mode}");
            }
            catch (Exception ex)
            {
                LogEvent($"Error setting window mode {mode}: {ex.Message}");
            }
        }
        
        #endregion
        
        #region Note Management
        
        /// <summary>
        /// Load note content from file with enhanced error handling
        /// </summary>
        private void LoadNote()
        {
            try
            {
                if (File.Exists(_noteFilePath))
                {
                    var content = File.ReadAllText(_noteFilePath);
                    
                    Dispatcher.Invoke(() => {
                        try
                        {
                            var textBox = FindName("MainTextBox") as TextBox;
                            if (textBox != null)
                            {
                                textBox.Text = content;
                                LogEvent($"Note loaded successfully ({content.Length} characters)");
                            }
                            else
                            {
                                LogEvent("Warning: MainTextBox not found during note loading");
                            }
                        }
                        catch (Exception ex)
                        {
                            LogEvent($"Error setting text content: {ex.Message}");
                        }
                    });
                }
                else
                {
                    LogEvent("No existing note file found");
                }
            }
            catch (Exception ex)
            {
                LogEvent($"Error loading note: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Save note content to file with enhanced error handling and performance optimization
        /// </summary>
        private void SaveNote()
        {
            if (_isStealthMode)
            {
                ShowStealthError("Cannot save while in stealth mode");
                return;
            }
            
            try
            {
                var textBox = FindName("MainTextBox") as TextBox;
                if (textBox != null)
                {
                    lock (_saveLock)
                    {
                        var content = textBox.Text;
                        File.WriteAllText(_noteFilePath, content);
                        _lastSaveTime = DateTime.Now;
                        LogEvent($"Note saved manually ({content.Length} characters)");
                        
                        // Show success message with stealth properties
                        ShowMessage("Note saved successfully!", "Success", MessageBoxImage.Information);
                    }
                }
                else
                {
                    LogEvent("Error: MainTextBox not found during save operation");
                    ShowMessage("Error: Text editor not found", "Save Error", MessageBoxImage.Error);
                }
            }
            catch (UnauthorizedAccessException ex)
            {
                LogEvent($"Access denied saving note: {ex.Message}");
                ShowMessage("Access denied. Please check file permissions.", "Save Error", MessageBoxImage.Error);
            }
            catch (IOException ex)
            {
                LogEvent($"IO error saving note: {ex.Message}");
                ShowMessage("File system error. Please try again.", "Save Error", MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                LogEvent($"Unexpected error saving note: {ex.Message}");
                ShowMessage($"Unexpected error: {ex.Message}", "Save Error", MessageBoxImage.Error);
            }
        }
        
        /// <summary>
        /// Auto-save timer event handler with performance optimization
        /// </summary>
        private void AutoSaveTimer_Elapsed(object? sender, ElapsedEventArgs e)
        {
            if (!_isStealthMode && _isInitialized)
            {
                try
                {
                    // Prevent too frequent saves
                    if ((DateTime.Now - _lastSaveTime).TotalSeconds < 3)
                    {
                        return;
                    }
                    
                    Dispatcher.BeginInvoke(() =>
                    {
                        try
                        {
                            var textBox = FindName("MainTextBox") as TextBox;
                            if (textBox != null && !string.IsNullOrEmpty(textBox.Text))
                            {
                                lock (_saveLock)
                                {
                                    File.WriteAllText(_noteFilePath, textBox.Text);
                                    _lastSaveTime = DateTime.Now;
                                    LogEvent($"Auto-save completed ({textBox.Text.Length} characters)");
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            LogEvent($"Auto-save error: {ex.Message}");
                        }
                    });
                }
                catch (Exception ex)
                {
                    LogEvent($"Auto-save timer error: {ex.Message}");
                }
            }
        }
        
        #endregion
        
        #region Event Handlers
        
        /// <summary>
        /// Theme mode selection changed with error handling
        /// </summary>
        private void ThemeModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            try
            {
                var comboBox = sender as ComboBox;
                if (comboBox?.SelectedIndex >= 0 && _isInitialized)
                {
                    _currentTheme = (ThemeMode)comboBox.SelectedIndex;
                    ((App)Application.Current).ApplyTheme(_currentTheme);
                    _config.UIMode = _currentTheme;
                    SaveConfiguration();
                    LogEvent($"Theme changed to: {_currentTheme}");
                }
            }
            catch (Exception ex)
            {
                LogEvent($"Error changing theme: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Window mode button click with dynamic icon updates
        /// </summary>
        private void WindowModeButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                CycleWindowMode();
                UpdateWindowModeIcon();
            }
            catch (Exception ex)
            {
                LogEvent($"Error in window mode button click: {ex.Message}");
            }
        }

        /// <summary>
        /// Update the window mode icon based on current mode
        /// </summary>
        private void UpdateWindowModeIcon()
        {
            try
            {
                var iconPath = FindName("WindowModeIcon") as System.Windows.Shapes.Path;
                if (iconPath != null)
                {
                    string iconData = _currentWindowMode switch
                    {
                        WindowMode.Compact => "M4,4H20A2,2 0 0,1 22,6V18A2,2 0 0,1 20,20H4A2,2 0 0,1 2,18V6A2,2 0 0,1 4,4M4,6V18H20V6H4Z", // Compact
                        WindowMode.Simple => "M4,6H20V8H4V6M4,10H20V12H4V10M4,14H20V16H4V14M4,18H20V20H4V18Z", // Simple
                        WindowMode.FullScreen => "M5,5H10V7H7V10H5V5M14,5H19V10H17V7H14V5M17,14H19V19H14V17H17V14M10,17V19H5V14H7V17H10Z", // Fullscreen
                        _ => "M4,4H20A2,2 0 0,1 22,6V18A2,2 0 0,1 20,20H4A2,2 0 0,1 2,18V6A2,2 0 0,1 4,4M4,6V18H20V6H4Z"
                    };
                    
                    iconPath.Data = System.Windows.Media.Geometry.Parse(iconData);
                    
                    // Update tooltip
                    var button = FindName("WindowModeButton") as Button;
                    if (button != null)
                    {
                        button.ToolTip = $"Toggle Window Mode (Ctrl+Shift+F) - Current: {_currentWindowMode}";
                    }
                }
            }
            catch (Exception ex)
            {
                LogEvent($"Error updating window mode icon: {ex.Message}");
            }
        }

        /// <summary>
        /// Close button click - save and exit
        /// </summary>
        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                LogEvent("Close button clicked");
                
                // Auto-save before closing if not in stealth mode
                if (!_isStealthMode)
                {
                    var textBox = FindName("MainTextBox") as TextBox;
                    if (textBox != null && !string.IsNullOrEmpty(textBox.Text))
                    {
                        try
                        {
                            lock (_saveLock)
                            {
                                File.WriteAllText(_noteFilePath, textBox.Text);
                                LogEvent("Auto-save on close completed");
                            }
                        }
                        catch (Exception saveEx)
                        {
                            LogEvent($"Error auto-saving on close: {saveEx.Message}");
                        }
                    }
                }
                
                Application.Current.Shutdown();
            }
            catch (Exception ex)
            {
                LogEvent($"Error in close button click: {ex.Message}");
                Application.Current.Shutdown();
            }
        }

        /// <summary>
        /// Header border mouse down - enable window dragging
        /// </summary>
        private void HeaderBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            try
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    DragMove();
                    LogEvent("Window dragged via header");
                }
            }
            catch (Exception ex)
            {
                LogEvent($"Error during window drag: {ex.Message}");
            }
        }

        /// <summary>
        /// Help button click - open help window
        /// </summary>
        private void HelpButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var helpWindow = new HelpWindow(this);
                helpWindow.Owner = this;
                helpWindow.ShowDialog();
                LogEvent("Help window opened");
            }
            catch (Exception ex)
            {
                LogEvent($"Error opening help window: {ex.Message}");
                ShowMessage("Error opening help window. Please check the application logs.", "Help Error", MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Property to expose stealth mode status for help window
        /// </summary>
        public bool IsStealthModeEnabled => _isStealthMode;

        /// <summary>
        /// Text changed event handler with debouncing for performance
        /// </summary>
        private void MainTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            try
            {
                // Debounce auto-save - reset timer on each change
                if (_autoSaveTimer != null && _isInitialized && !_isStealthMode)
                {
                    _autoSaveTimer.Stop();
                    _autoSaveTimer.Start();
                }
            }
            catch (Exception ex)
            {
                LogEvent($"Error in text changed event: {ex.Message}");
            }
        }

        /// <summary>
        /// Save button click event handler
        /// </summary>
        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_isStealthMode)
                {
                    ShowStealthError("Saving is disabled in stealth mode to maintain invisibility. Toggle stealth mode off to save your notes.");
                    return;
                }
                
                SaveNote();
                LogEvent("Manual save triggered via Save button");
            }
            catch (Exception ex)
            {
                LogEvent($"Error in save button click: {ex.Message}");
                ShowMessage($"Error saving note: {ex.Message}", "Save Error", MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Clear button click event handler
        /// </summary>
        private void ClearButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var result = ShowMessage("Are you sure you want to clear all text? This action cannot be undone.", 
                    "Clear Text", MessageBoxImage.Question, MessageBoxButton.YesNo);
                
                if (result == MessageBoxResult.Yes)
                {
                    var textBox = FindName("MainTextBox") as TextBox;
                    if (textBox != null)
                    {
                        textBox.Clear();
                        LogEvent("Text cleared via Clear button");
                    }
                }
            }
            catch (Exception ex)
            {
                LogEvent($"Error in clear button click: {ex.Message}");
                ShowMessage($"Error clearing text: {ex.Message}", "Clear Error", MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// Hide button click event handler
        /// </summary>
        private void HideButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                Hide();
                LogEvent("Window hidden via Hide button");
            }
            catch (Exception ex)
            {
                LogEvent($"Error in hide button click: {ex.Message}");
            }
        }

        /// <summary>
        /// Stealth mode button click event handler
        /// </summary>
        private void StealthModeButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                ToggleStealthMode();
            }
            catch (Exception ex)
            {
                LogEvent($"Error in stealth mode button click: {ex.Message}");
            }
        }

        /// <summary>
        /// Settings button click event handler (placeholder for future implementation)
        /// </summary>
        private void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                ShowMessage("Settings dialog is planned for future releases. Current settings are automatically saved.", 
                    "Settings", MessageBoxImage.Information);
                LogEvent("Settings button clicked - feature not yet implemented");
            }
            catch (Exception ex)
            {
                LogEvent($"Error in settings button click: {ex.Message}");
            }
        }
        #endregion
        
        #region Helper Methods
        
        /// <summary>
        /// Toggle stealth mode on/off with comprehensive error handling
        /// </summary>
        private void ToggleStealthMode()
        {
            try
            {
                var windowInteropHelper = new WindowInteropHelper(this);
                var hwnd = windowInteropHelper.Handle;
                
                if (hwnd == IntPtr.Zero)
                {
                    LogEvent("Error: Cannot toggle stealth mode - invalid window handle");
                    return;
                }
                
                if (_isStealthMode)
                {
                    DisableStealthMode(hwnd);
                    Opacity = 1.0; // Full opacity when not in stealth mode
                }
                else
                {
                    EnableStealthMode(hwnd);
                    Opacity = _config.StealthOpacity; // Configured stealth opacity
                }
                
                UpdateStealthModeUI();
            }
            catch (Exception ex)
            {
                LogEvent($"Error toggling stealth mode: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Show error message with stealth properties and enhanced styling
        /// </summary>
        private void ShowStealthError(string message)
        {
            try
            {
                var errorWindow = new Window
                {
                    Title = "StealthNote",
                    Width = 350,
                    Height = 180,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Owner = this,
                    WindowStyle = WindowStyle.ToolWindow,
                    Topmost = true,
                    ShowInTaskbar = false,
                    ResizeMode = ResizeMode.NoResize
                };
                
                // Apply stealth mode to error window if main window is in stealth mode
                if (_isStealthMode)
                {
                    errorWindow.Loaded += (s, e) =>
                    {
                        var errorHwnd = new WindowInteropHelper(errorWindow).Handle;
                        if (errorHwnd != IntPtr.Zero)
                        {
                            SetWindowDisplayAffinity(errorHwnd, WDA_EXCLUDEFROMCAPTURE);
                        }
                    };
                }
                
                var textBlock = new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(20),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    FontSize = 14
                };
                
                errorWindow.Content = textBlock;
                errorWindow.ShowDialog();
            }
            catch (Exception ex)
            {
                LogEvent($"Error showing stealth error dialog: {ex.Message}");
            }
        }
        
        /// <summary>
        /// Show message with stealth properties support
        /// </summary>
        private MessageBoxResult ShowMessage(string message, string title, MessageBoxImage icon, MessageBoxButton button = MessageBoxButton.OK)
        {
            try
            {
                // In stealth mode, use custom dialog
                if (_isStealthMode)
                {
                    ShowStealthError(message);
                    return MessageBoxResult.OK;
                }
                else
                {
                    return MessageBox.Show(message, $"StealthNote - {title}", button, icon);
                }
            }
            catch (Exception ex)
            {
                LogEvent($"Error showing message: {ex.Message}");
                return MessageBoxResult.OK;
            }
        }
        
        /// <summary>
        /// Log application events with enhanced formatting and thread safety
        /// </summary>
        private void LogEvent(string message)
        {
            try
            {
                lock (_saveLock)
                {
                    string logEntry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}: [MAIN] {message}";
                    File.AppendAllText(_logFilePath, logEntry + Environment.NewLine);
                }
            }
            catch
            {
                // Ignore logging errors to prevent cascading issues
            }
        }
        
        #endregion
        
        #region Cleanup
        
        protected override void OnClosing(CancelEventArgs e)
        {
            try
            {
                LogEvent("Window closing initiated");
                
                // Save current state before closing
                if (!_isStealthMode)
                {
                    SaveNote();
                }
                
                base.OnClosing(e);
            }
            catch (Exception ex)
            {
                LogEvent($"Error during window closing: {ex.Message}");
            }
        }
        
        protected override void OnClosed(EventArgs e)
        {
            try
            {
                LogEvent("Window closed event triggered");
                
                // Unregister hotkeys
                var windowInteropHelper = new WindowInteropHelper(this);
                var hwnd = windowInteropHelper.Handle;
                
                if (hwnd != IntPtr.Zero)
                {
                    UnregisterHotKey(hwnd, HOTKEY_ID_SHOW_HIDE);
                    UnregisterHotKey(hwnd, HOTKEY_ID_WINDOW_MODE);
                    UnregisterHotKey(hwnd, HOTKEY_ID_STEALTH_MODE);
                    LogEvent("Hotkeys unregistered");
                }
                
                // Stop auto-save timer
                try
                {
                    _autoSaveTimer?.Stop();
                    _autoSaveTimer?.Dispose();
                    LogEvent("Auto-save timer stopped and disposed");
                }
                catch (Exception ex)
                {
                    LogEvent($"Error disposing auto-save timer: {ex.Message}");
                }
                
                LogEvent("Application shutdown completed");
                
                base.OnClosed(e);
            }
            catch (Exception ex)
            {
                LogEvent($"Error during cleanup: {ex.Message}");
            }
        }
        
        #endregion
    }
    
    #region Supporting Classes and Enums
    
    /// <summary>
    /// Application configuration class with validation
    /// </summary>
    public class Configuration
    {
        public ThemeMode UIMode { get; set; } = ThemeMode.Dark;
        public WindowMode WindowMode { get; set; } = WindowMode.Simple;
        public double StealthOpacity { get; set; } = 0.7;
        public HotkeyConfig ShowHideHotkey { get; set; } = new HotkeyConfig();
        public HotkeyConfig WindowModeHotkey { get; set; } = new HotkeyConfig();
        public HotkeyConfig StealthModeHotkey { get; set; } = new HotkeyConfig();
    }
    
    /// <summary>
    /// Hotkey configuration class
    /// </summary>
    public class HotkeyConfig
    {
        public bool Ctrl { get; set; } = true;
        public bool Shift { get; set; } = true;
        public bool Alt { get; set; } = false;
        public string Key { get; set; } = "H";
    }
    
    /// <summary>
    /// Window display modes
    /// </summary>
    public enum WindowMode
    {
        Compact,
        Simple,
        FullScreen
    }
    
    #endregion
}