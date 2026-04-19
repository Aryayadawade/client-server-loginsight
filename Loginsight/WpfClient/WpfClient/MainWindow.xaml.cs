using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Data;
using System.Linq;

namespace WpfClient
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        TcpClient client;
        NetworkStream stream;
        Thread clientThread;
        string filePath;
        Window1 studentWindow;

        string Ip;
        int Port;

        public MainWindow()
        {
            InitializeComponent();
            cmbPorts.SelectedIndex = 0;//default port

        }

        private void Connect_Click(object sender, RoutedEventArgs e)
        {
            Ip = txtIp.Text.Trim();
            if (cmbPorts.SelectedItem == null)
            {
                MessageBox.Show("Please Select a port", "Port Required", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            Port = int.Parse(
                ((ComboBoxItem)cmbPorts.SelectedItem).Content.ToString()
            );

            btnConnect.IsEnabled = false;
            clientThread = new Thread(connectToServer);
            clientThread.IsBackground = true;
            clientThread.Start();
        }
        void connectToServer()
        {
            try
            {
                client = new TcpClient(Ip, Port);//152.58.6.170
                Log("TRYING TO CONNECT TO SERVER...");
                stream = client.GetStream();
                Log($"CONNECTED TO SERVER {Ip}:{Port}");
                byte[] buffer = new byte[1024];

                Thread.Sleep(500);
                LoadFilesFromServer();
                LoadDbTablesFromServer();
                while (client != null && client.Connected)
                {
                    int bytesRead = stream.Read(buffer, 0, buffer.Length);
                    if (bytesRead == 0)
                    {
                        Log("Disconnected from server.");
                        break;
                    }
                    string message = Encoding.UTF8.GetString(buffer, 0, bytesRead);

                    // CHECK TYPE OF MESSAGE
                    if (message.StartsWith("FILE_LIST|"))
                    {
                        var files = message.Replace("FILE_LIST|", "")
                                           .Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);

                        Dispatcher.Invoke(() =>
                        {
                            cmbFiles.ItemsSource = files;
                        });
                    }
                    else if (message.StartsWith("TABLES|"))
                    {
                        var tables = message.Replace("TABLES|", "")
                                            .Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);

                        Dispatcher.Invoke(() =>
                        {
                            cmbDBFiles.ItemsSource = tables;
                        });
                    }

                    else if (message.StartsWith("DATA|"))
                    {
                        ShowTable(message.Replace("DATA|", ""));
                    }
                    else if (message.StartsWith("FILE_DATA|"))
                    {
                        ShowTable(message.Replace("FILE_DATA|", ""));
                    }
                    else if (message.Contains("|") && message.Contains(",")) // ✅ FIX
                    {
                        ShowTable(message);
                    }
                    else
                    {
                        Log("SERVER: " + message);
                    }

                    // Log("SERVER: " + message);
                    // Check if message is already a DateTime (auto reply from server)
                    DateTime parsedDate;
                    bool isAutoReply = DateTime.TryParseExact(
                        message,
                        "yyyy-MM-dd HH:mm:ss",
                        null,
                        System.Globalization.DateTimeStyles.None,
                        out parsedDate
                    );

                    if (!isAutoReply)
                    {
                        // Send automatic date-time reply
                        string reply = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                        byte[] data = Encoding.UTF8.GetBytes(reply);
                        stream.Write(data, 0, data.Length);
                        Log("Client: " + reply);
                    }
                }
            }
            catch (Exception ex)
            {
                Log(ex.Message);
            }
        }


        private void Send_Click(object sender, RoutedEventArgs e)
        {
            if (stream == null) return;
            byte[] data = Encoding.UTF8.GetBytes(txtMessage.Text);
            stream.Write(data, 0, data.Length);

            Log("Client: " + txtMessage.Text);
            txtMessage.Clear();
        }
        void Log(string message)
        {
            string folder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) + "\\WpfTcpLogs";

            if (!Directory.Exists(folder))
                Directory.CreateDirectory(folder);

            filePath = folder + "\\ClientLogs.txt";

            string logText =
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "|" + message + Environment.NewLine;

            try
            {
                File.AppendAllText(filePath, logText);
            }
            catch (Exception ex)
            {

                // If file is locked, log to UI only
                // Dispatcher.Invoke(() => txtLog.AppendText("File write error: " + ex.Message + Environment.NewLine));
            }

            Dispatcher.Invoke(new Action(() =>
            {
                txtLog.AppendText(logText);
            }));

        }

        private void StartServer_Click(object sender, RoutedEventArgs e)
        {

        }

        private void OpenLog_Click(object sender, RoutedEventArgs e)
        {
            if (File.Exists(filePath))
            {
                Process.Start(filePath);
            }
            else
            {
                MessageBox.Show("Log file not found!");
            }
        }

        private void ClearLog_Click(object sender, RoutedEventArgs e)
        {
            if (File.Exists(filePath))
            {

                File.WriteAllText(filePath, string.Empty);
                MessageBox.Show("Log Cleared successfully");

            }
            else
            {
                MessageBox.Show("Log file not found!");
            }
        }

        private void ClearTable_click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
       "Are you sure you want to clear the table?",
       "Confirmation",
       MessageBoxButton.YesNo,
       MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                if (studentWindow != null)
                {
                    studentWindow.ClearTable();
                }
            }
        }
        void LoadDbTablesFromServer()
        {
            byte[] data = Encoding.UTF8.GetBytes("GET_DB_TABLES");
            stream.Write(data, 0, data.Length);
        }
        //void FetchTableData(string tableName)
        //{
        //    byte[] data = Encoding.UTF8.GetBytes("GET_TABLE_DATA|" + tableName);
        //    stream.Write(data, 0, data.Length);

        //    byte[] buffer = new byte[8192];
        //    int bytes = stream.Read(buffer, 0, buffer.Length);

        //    string response = Encoding.UTF8.GetString(buffer, 0, bytes);

        //    if (response.StartsWith("DATA|"))
        //    {
        //        string dataPart = response.Substring(5);

        //        var rows = dataPart.Split('|');

        //        DataTable table = new DataTable();

        //        // headers
        //        var headers = rows[0].Split(',');
        //        foreach (var h in headers)
        //            table.Columns.Add(h);

        //        // data
        //        for (int i = 1; i < rows.Length; i++)
        //        {
        //            table.Rows.Add(rows[i].Split(','));
        //        }

        //       Window1 win = new Window1();
        //        win.Show();
        //        win.LoadTable(table);
        //    }
        //}
        void LoadFilesFromServer()
        {
            try
            {
                string request = "GET_FILE_LIST";
                byte[] data = Encoding.UTF8.GetBytes(request);
                stream.Write(data, 0, data.Length);

                byte[] buffer = new byte[4096];
                int bytesRead = stream.Read(buffer, 0, buffer.Length);

                string response = Encoding.UTF8.GetString(buffer, 0, bytesRead);

                var files = response.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);

                Dispatcher.Invoke(() =>
                {
                    cmbFiles.ItemsSource = files;
                });
            }
            catch (Exception ex)
            {
                Log("Error loading files: " + ex.Message);
            }
        }
        //void FetchTableData(string tableName)
        //{
        //    byte[] data = Encoding.UTF8.GetBytes("GET_TABLE_DATA|" + tableName);
        //    stream.Write(data, 0, data.Length);

        //    byte[] buffer = new byte[8192];
        //    int bytes = stream.Read(buffer, 0, buffer.Length);

        //    string response = Encoding.UTF8.GetString(buffer, 0, bytes);

        //    if (response.StartsWith("DATA|"))
        //    {
        //        string dataPart = response.Substring(5);

        //        var rows = dataPart.Split('|');

        //        DataTable table = new DataTable();

        //        // headers
        //        var headers = rows[0].Split(',');
        //        foreach (var h in headers)
        //            table.Columns.Add(h);

        //        // data
        //        for (int i = 1; i < rows.Length; i++)
        //        {
        //            table.Rows.Add(rows[i].Split(','));
        //        }

        //        Window1 win = new Window1();
        //        win.Show();
        //        win.LoadTable(table);
        //    }
        //}

        private void fetchFile_Click(object sender, RoutedEventArgs e)
        {
            if (cmbFiles.SelectedItem == null)
            {
                MessageBox.Show("Please select a file");
                return;
            }

            // IMPORTANT LINE (missing in your code)
            string selectedFile = cmbFiles.SelectedItem.ToString();

            string request = "GET_FILE|" + selectedFile;
            byte[] data = Encoding.UTF8.GetBytes(request);
            stream.Write(data, 0, data.Length);
        }
        private void Refresh_click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Save selected table
                string selectedTable = cmbDBFiles.SelectedItem?.ToString();

                // Reload tables from server
                LoadDbTablesFromServer();

                // Small delay 
                Thread.Sleep(200);

                // Fetch data again
                if (!string.IsNullOrEmpty(selectedTable))
                {
                    string request = "GET_TABLE_DATA|" + selectedTable;
                    byte[] data = Encoding.UTF8.GetBytes(request);
                    stream.Write(data, 0, data.Length);
                }

                Log("Data refreshed successfully");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Refresh error: " + ex.Message);
            }
        }
        private void DB_click(object sender, RoutedEventArgs e)
        {
            if (cmbDBFiles.SelectedItem == null)
            {
                MessageBox.Show("Please select a table");
                return;
            }

            string selectedTable = cmbDBFiles.SelectedItem.ToString();

            string request = "GET_TABLE_DATA|" + selectedTable;
            byte[] data = Encoding.UTF8.GetBytes(request);
            stream.Write(data, 0, data.Length);
        }
        void ShowTable(string response)
        {
            try
            {
                var rows = response.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);

                if (rows.Length == 0) return;

                DataTable table = new DataTable();

                var headers = rows[0].Split(',');
                foreach (var h in headers)
                    table.Columns.Add(h);

                for (int i = 1; i < rows.Length; i++)
                {
                    var cols = rows[i].Split(',');

                    if (cols.Length < headers.Length)
                        Array.Resize(ref cols, headers.Length);

                    table.Rows.Add(cols);
                }

                Dispatcher.Invoke(() =>
                {
                    if (studentWindow == null || !studentWindow.IsVisible)
                    {
                        studentWindow = new Window1();
                        studentWindow.Show();
                    }

                    studentWindow.LoadTable(table);
                });
            }
            catch (Exception ex)
            {
                Log("Table Error: " + ex.Message);
            }
        }

    }
}