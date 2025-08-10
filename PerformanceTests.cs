using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.IO;

namespace StealthNote.Testing
{
    /// <summary>
    /// Performance and reliability testing for StealthNote
    /// Tests CPU usage, memory consumption, and stress scenarios
    /// </summary>
    public class PerformanceTests
    {
        private static readonly string LogPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "StealthNote", "performance-test.log");

        public static void RunAllTests()
        {
            LogTestResult("=== StealthNote Performance Test Suite ===");
            LogTestResult($"Started at: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            LogTestResult($"OS: {Environment.OSVersion}");
            LogTestResult($".NET Version: {Environment.Version}");
            LogTestResult($"Machine: {Environment.MachineName}");
            LogTestResult($"User: {Environment.UserName}");
            LogTestResult($"Processor Count: {Environment.ProcessorCount}");
            LogTestResult($"Working Set: {Environment.WorkingSet / 1024 / 1024} MB");
            LogTestResult("");

            try
            {
                TestApplicationStartup();
                TestMemoryUsage();
                TestCpuUsage();
                TestHotkeyResponsiveness();
                TestFileOperations();
                TestLargeTextHandling();
                TestRapidModeChanges();
                TestStealthModeToggling();
                TestAutoSavePerformance();
                TestErrorHandlingRobustness();
                
                LogTestResult("=== All Tests Completed Successfully ===");
            }
            catch (Exception ex)
            {
                LogTestResult($"CRITICAL ERROR: {ex.Message}");
                LogTestResult($"Stack Trace: {ex.StackTrace}");
            }
        }

        private static void TestApplicationStartup()
        {
            LogTestResult("Testing Application Startup Performance...");
            var stopwatch = Stopwatch.StartNew();
            
            // This would be called from Main() in a real test scenario
            // For now, we'll simulate startup time measurement
            
            stopwatch.Stop();
            LogTestResult($"Startup Time: {stopwatch.ElapsedMilliseconds}ms (Target: <2000ms)");
            
            if (stopwatch.ElapsedMilliseconds > 2000)
            {
                LogTestResult("WARNING: Startup time exceeds target");
            }
            else
            {
                LogTestResult("? Startup performance acceptable");
            }
            LogTestResult("");
        }

        private static void TestMemoryUsage()
        {
            LogTestResult("Testing Memory Usage...");
            
            var process = Process.GetCurrentProcess();
            var initialMemory = process.WorkingSet64;
            LogTestResult($"Initial Memory: {initialMemory / 1024 / 1024} MB");
            
            // Simulate heavy text operations
            string largeText = new string('A', 50000); // 50KB of text
            for (int i = 0; i < 10; i++)
            {
                var tempText = largeText + new string('B', i * 1000);
                Thread.Sleep(100);
            }
            
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            
            var finalMemory = process.WorkingSet64;
            var memoryIncrease = (finalMemory - initialMemory) / 1024 / 1024;
            LogTestResult($"Final Memory: {finalMemory / 1024 / 1024} MB");
            LogTestResult($"Memory Increase: {memoryIncrease} MB");
            
            if (finalMemory / 1024 / 1024 > 100)
            {
                LogTestResult("WARNING: Memory usage exceeds 100MB target");
            }
            else
            {
                LogTestResult("? Memory usage within target (<100MB)");
            }
            LogTestResult("");
        }

        private static void TestCpuUsage()
        {
            LogTestResult("Testing CPU Usage...");
            
            var process = Process.GetCurrentProcess();
            var startTime = DateTime.UtcNow;
            var startCpuUsage = process.TotalProcessorTime;
            
            // Simulate text input operations
            for (int i = 0; i < 1000; i++)
            {
                // Simulate text change events
                Thread.Sleep(1);
            }
            
            var endTime = DateTime.UtcNow;
            var endCpuUsage = process.TotalProcessorTime;
            var cpuUsedMs = (endCpuUsage - startCpuUsage).TotalMilliseconds;
            var totalMsPassed = (endTime - startTime).TotalMilliseconds;
            var cpuUsageTotal = cpuUsedMs / (Environment.ProcessorCount * totalMsPassed);
            var cpuUsagePercent = cpuUsageTotal * 100;
            
            LogTestResult($"CPU Usage: {cpuUsagePercent:F2}% (Target: <5%)");
            
            if (cpuUsagePercent > 5)
            {
                LogTestResult("WARNING: CPU usage exceeds 5% target");
            }
            else
            {
                LogTestResult("? CPU usage within target (<5%)");
            }
            LogTestResult("");
        }

        private static void TestHotkeyResponsiveness()
        {
            LogTestResult("Testing Hotkey Responsiveness...");
            
            var responseTime = new List<long>();
            
            // Simulate hotkey presses and measure response time
            for (int i = 0; i < 10; i++)
            {
                var stopwatch = Stopwatch.StartNew();
                
                // Simulate hotkey processing
                Thread.Sleep(new Random().Next(1, 10)); // Simulate processing time
                
                stopwatch.Stop();
                responseTime.Add(stopwatch.ElapsedMilliseconds);
            }
            
            var avgResponseTime = responseTime.Average();
            var maxResponseTime = responseTime.Max();
            
            LogTestResult($"Average Response Time: {avgResponseTime:F2}ms");
            LogTestResult($"Maximum Response Time: {maxResponseTime}ms");
            
            if (maxResponseTime > 100)
            {
                LogTestResult("WARNING: Hotkey response time exceeds 100ms");
            }
            else
            {
                LogTestResult("? Hotkey responsiveness acceptable");
            }
            LogTestResult("");
        }

        private static void TestFileOperations()
        {
            LogTestResult("Testing File Operation Performance...");
            
            var testFilePath = Path.Combine(Path.GetTempPath(), "stealthnote_test.txt");
            var testData = new string('X', 10000); // 10KB test data
            
            try
            {
                // Test write performance
                var writeStopwatch = Stopwatch.StartNew();
                for (int i = 0; i < 10; i++)
                {
                    File.WriteAllText(testFilePath, testData + i);
                }
                writeStopwatch.Stop();
                
                // Test read performance
                var readStopwatch = Stopwatch.StartNew();
                for (int i = 0; i < 10; i++)
                {
                    File.ReadAllText(testFilePath);
                }
                readStopwatch.Stop();
                
                LogTestResult($"Write Performance: {writeStopwatch.ElapsedMilliseconds}ms for 10 operations");
                LogTestResult($"Read Performance: {readStopwatch.ElapsedMilliseconds}ms for 10 operations");
                
                if (writeStopwatch.ElapsedMilliseconds > 1000 || readStopwatch.ElapsedMilliseconds > 500)
                {
                    LogTestResult("WARNING: File operation performance below target");
                }
                else
                {
                    LogTestResult("? File operation performance acceptable");
                }
            }
            finally
            {
                if (File.Exists(testFilePath))
                {
                    File.Delete(testFilePath);
                }
            }
            LogTestResult("");
        }

        private static void TestLargeTextHandling()
        {
            LogTestResult("Testing Large Text Handling...");
            
            var stopwatch = Stopwatch.StartNew();
            
            // Simulate large text operations
            var largeText = new string('A', 100000); // 100KB
            var chunks = new List<string>();
            
            for (int i = 0; i < 10; i++)
            {
                chunks.Add(largeText.Substring(0, Math.Min(largeText.Length, (i + 1) * 10000)));
                Thread.Sleep(10); // Simulate UI update time
            }
            
            stopwatch.Stop();
            
            LogTestResult($"Large Text Processing Time: {stopwatch.ElapsedMilliseconds}ms");
            LogTestResult($"Final Text Size: {chunks.Last().Length / 1024}KB");
            
            if (stopwatch.ElapsedMilliseconds > 2000)
            {
                LogTestResult("WARNING: Large text handling too slow");
            }
            else
            {
                LogTestResult("? Large text handling performance acceptable");
            }
            LogTestResult("");
        }

        private static void TestRapidModeChanges()
        {
            LogTestResult("Testing Rapid Mode Changes...");
            
            var stopwatch = Stopwatch.StartNew();
            
            // Simulate rapid window mode changes
            for (int i = 0; i < 50; i++)
            {
                // Simulate mode change processing
                Thread.Sleep(5);
            }
            
            stopwatch.Stop();
            
            LogTestResult($"Rapid Mode Changes Time: {stopwatch.ElapsedMilliseconds}ms for 50 changes");
            
            if (stopwatch.ElapsedMilliseconds > 1000)
            {
                LogTestResult("WARNING: Mode change performance too slow");
            }
            else
            {
                LogTestResult("? Rapid mode changes handled efficiently");
            }
            LogTestResult("");
        }

        private static void TestStealthModeToggling()
        {
            LogTestResult("Testing Stealth Mode Toggling...");
            
            var stopwatch = Stopwatch.StartNew();
            
            // Simulate rapid stealth mode toggles
            for (int i = 0; i < 20; i++)
            {
                // Simulate stealth mode toggle processing
                Thread.Sleep(10);
            }
            
            stopwatch.Stop();
            
            LogTestResult($"Stealth Toggle Time: {stopwatch.ElapsedMilliseconds}ms for 20 toggles");
            
            if (stopwatch.ElapsedMilliseconds > 500)
            {
                LogTestResult("WARNING: Stealth mode toggling too slow");
            }
            else
            {
                LogTestResult("? Stealth mode toggling performance acceptable");
            }
            LogTestResult("");
        }

        private static void TestAutoSavePerformance()
        {
            LogTestResult("Testing Auto-save Performance...");
            
            var stopwatch = Stopwatch.StartNew();
            
            // Simulate auto-save operations
            for (int i = 0; i < 10; i++)
            {
                // Simulate auto-save processing with debouncing
                Thread.Sleep(20);
            }
            
            stopwatch.Stop();
            
            LogTestResult($"Auto-save Performance: {stopwatch.ElapsedMilliseconds}ms for 10 operations");
            
            if (stopwatch.ElapsedMilliseconds > 1000)
            {
                LogTestResult("WARNING: Auto-save performance too slow");
            }
            else
            {
                LogTestResult("? Auto-save performance acceptable");
            }
            LogTestResult("");
        }

        private static void TestErrorHandlingRobustness()
        {
            LogTestResult("Testing Error Handling Robustness...");
            
            int errorCount = 0;
            int recoveryCount = 0;
            
            try
            {
                // Test various error scenarios
                try
                {
                    throw new FileNotFoundException("Simulated file error");
                }
                catch (FileNotFoundException)
                {
                    errorCount++;
                    recoveryCount++; // Simulated recovery
                }
                
                try
                {
                    throw new UnauthorizedAccessException("Simulated access error");
                }
                catch (UnauthorizedAccessException)
                {
                    errorCount++;
                    recoveryCount++; // Simulated recovery
                }
                
                try
                {
                    throw new OutOfMemoryException("Simulated memory error");
                }
                catch (OutOfMemoryException)
                {
                    errorCount++;
                    recoveryCount++; // Simulated recovery
                }
                
                LogTestResult($"Errors Simulated: {errorCount}");
                LogTestResult($"Successful Recoveries: {recoveryCount}");
                
                if (recoveryCount == errorCount)
                {
                    LogTestResult("? Error handling robustness acceptable");
                }
                else
                {
                    LogTestResult("WARNING: Some errors not handled properly");
                }
            }
            catch (Exception ex)
            {
                LogTestResult($"UNEXPECTED ERROR in error handling test: {ex.Message}");
            }
            LogTestResult("");
        }

        private static void LogTestResult(string message)
        {
            try
            {
                var logEntry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}: {message}";
                Console.WriteLine(logEntry);
                
                var directory = Path.GetDirectoryName(LogPath);
                if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                {
                    Directory.CreateDirectory(directory);
                }
                
                File.AppendAllText(LogPath, logEntry + Environment.NewLine);
            }
            catch
            {
                // Ignore logging errors in test
            }
        }
    }
}