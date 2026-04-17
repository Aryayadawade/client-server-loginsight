using MySql.Data.MySqlClient;
using Mysqlx.Crud;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using MySql.Data.MySqlClient;
using System.ComponentModel;


namespace Server1
{
    public partial class MainWindow : Window
    {
        TcpListener server;
        NetworkStream stream;
        Thread serverThread;
        string filePath;
        string serverIp;
        int serverPort;
        TcpClient client;
        string folder;
        object logLock = new object();
        string liveSessionLogs = "";
        string databaseFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "File data");
        string selectedDbFile = "";
        StudentTableWindow studentWindow;
        string dbName = "loginSight";
        string dbUser = "root";
        string dbPass = "pass123";
        string currentConnStr = "";


        HttpListener wsListener;
        List<WebSocket> wsClients = new List<WebSocket>();
        CancellationTokenSource cts = new CancellationTokenSource();

        DateTime lastRotation;
        System.Timers.Timer rotationTimer;
        volatile bool isServerRunning = false;
        public MainWindow()
        {
            InitializeComponent();
            cmbPorts.SelectedIndex = 0;
            lastRotation = DateTime.Now;
            folder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) + "\\WpfLogs";
            //RotateLogFile();
            LoadCsvFiles();
        }
        void ConnectDatabase()
        {
            try
            {
                currentConnStr = $"server=localhost;user={dbUser};password={dbPass};database={dbName};";

                using (MySqlConnection conn = new MySqlConnection(currentConnStr))
                {
                    conn.Open();
                }

                Log("Database Connected Successfully", true, "db_connected");

                // Load tables in dropdown
                LoadDatabaseTables();
            }
            catch (Exception ex)
            {
                Log("DB Connection Error: " + ex.Message, true, "db_error");
            }
        }
        private void StartServer_Click(object sender, RoutedEventArgs e)
        {
            serverIp = txtIp.Text.Trim();
            if (cmbPorts.SelectedItem != null)
            {
                serverPort = int.Parse(((ComboBoxItem)cmbPorts.SelectedItem).Content.ToString());
            }

            lastRotation = DateTime.Now;

            //reset cancellation token
            cts = new CancellationTokenSource();

            //restart websocket listener if stopped
            if (wsListener == null || !wsListener.IsListening)
            {

                wsListener = new HttpListener();
                wsListener.Prefixes.Add("http://localhost:8080/");
                wsListener.Start();
                Task.Run(() => HandleWebSocketConnections(cts.Token));
            }
            serverThread = new Thread(StartServer);
            serverThread.IsBackground = true;
            serverThread.Start();
        }
        string EscapeJson(string value)
        {
            if (value == null) return "";

            return value
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"")
                .Replace("\r", "")
                .Replace("\n", "")
                .Replace("\t", " ");
        }
        async Task HandleWebSocketConnections(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    var context = await wsListener.GetContextAsync();
                    if (context.Request.IsWebSocketRequest)
                    {
                        var wsContext = await context.AcceptWebSocketAsync(null);
                        var ws = wsContext.WebSocket;
                        wsClients.Add(ws);
                        string json = "{\"type\":\"status\",\"value\":\"connected\"}";
                        var buffer = Encoding.UTF8.GetBytes(json);
                        var segment = new ArraySegment<byte>(buffer);
                        await ws.SendAsync(segment, WebSocketMessageType.Text, true, CancellationToken.None);
                        _ = Task.Run(() => HandleWebSocketClient(ws, token));
                    }
                    else
                    {
                        string filePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "index.html");
                        if (File.Exists(filePath))
                        {
                            string content = File.ReadAllText(filePath);
                            byte[] buffer = Encoding.UTF8.GetBytes(content);
                            context.Response.ContentType = "text/html";
                            context.Response.ContentLength64 = buffer.Length;
                            await context.Response.OutputStream.WriteAsync(buffer, 0, buffer.Length);
                            context.Response.Close();
                        }
                        else
                        {
                            context.Response.StatusCode = 404;
                            context.Response.Close();
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log("WebSocket error: " + ex.Message);
                }
            }
        }

        async Task HandleWebSocketClient(WebSocket ws, CancellationToken token)
        {
            var buffer = new byte[1024];
            while (ws.State == WebSocketState.Open && !token.IsCancellationRequested)
            {
                try
                {

                    var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), token);
                    if (result.MessageType == WebSocketMessageType.Text)
                    {
                        string message = Encoding.UTF8.GetString(buffer, 0, result.Count);
                        Console.WriteLine("Received WebSocket message: " + message);

                        // --- Handle getFiles Command (New) ---


                        // JSON parse
                        //dynamic request = null;

                        // Check if message is JSON

                        if (message.StartsWith("connectDB|"))
                        {
                            try
                            {
                                var parts = message.Split('|');

                                dbName = parts[1];
                                dbUser = parts[2];
                                dbPass = parts[3];

                                currentConnStr = $"server=localhost;user={dbUser};password={dbPass};database={dbName};";

                                string connStr = $"server=localhost;user={dbUser};password={dbPass};database={dbName};";

                                using (MySqlConnection conn = new MySqlConnection(connStr))
                                {
                                    conn.Open();
                                }
                                LoadDatabaseTables();
                                // fetch tables dynamically
                                List<string> tables = new List<string>();

                                using (MySqlConnection conn = new MySqlConnection(connStr))
                                {
                                    conn.Open();

                                    MySqlCommand cmd = new MySqlCommand("SHOW TABLES", conn);
                                    MySqlDataReader reader = cmd.ExecuteReader();

                                    while (reader.Read())
                                    {
                                        tables.Add(reader.GetString(0));
                                    }
                                }

                                string json = Newtonsoft.Json.JsonConvert.SerializeObject(new
                                {
                                    type = "dbConnect",
                                    status = "success",
                                    tables = tables
                                });

                                await ws.SendAsync(
                                    new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)),
                                    WebSocketMessageType.Text,
                                    true,
                                    CancellationToken.None
                                );
                            }
                            catch (Exception ex)
                            {
                                string json = $"{{\"type\":\"dbConnect\",\"status\":\"error\",\"message\":\"{ex.Message}\"}}";

                                await ws.SendAsync(
                                    new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)),
                                    WebSocketMessageType.Text,
                                    true,
                                    CancellationToken.None
                                );
                            }
                        }
                        else if (message.StartsWith("getTableData|"))
                        {
                            var parts = message.Split('|');
                            string tableName = parts[1];
                            if (string.IsNullOrEmpty(currentConnStr))
                            {
                                var error = JsonConvert.SerializeObject(new
                                {
                                    type = "error",
                                    message = "Database not connected"
                                });

                                await ws.SendAsync(
                                    new ArraySegment<byte>(Encoding.UTF8.GetBytes(error)),
                                    WebSocketMessageType.Text,
                                    true,
                                    CancellationToken.None
                                );
                                continue;
                            }
                            try
                            {
                                List<string> columns = new List<string>();
                                List<Dictionary<string, string>> rows = new List<Dictionary<string, string>>();

                                using (MySqlConnection conn = new MySqlConnection(currentConnStr))
                                {
                                    conn.Open();

                                    string query = $"SELECT * FROM {tableName}";
                                    MySqlCommand cmd = new MySqlCommand(query, conn);
                                    MySqlDataReader reader = cmd.ExecuteReader();

                                    for (int i = 0; i < reader.FieldCount; i++)
                                        columns.Add(reader.GetName(i));

                                    while (reader.Read())
                                    {
                                        var row = new Dictionary<string, string>();

                                        foreach (var col in columns)
                                            row[col] = reader[col].ToString();

                                        rows.Add(row);
                                    }
                                }

                                var response = new
                                {
                                    type = "tableData",
                                    columns = columns,
                                    data = rows
                                };

                                string json = JsonConvert.SerializeObject(response);

                                await ws.SendAsync(
                                    new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)),
                                    WebSocketMessageType.Text,
                                    true,
                                    CancellationToken.None
                                );
                            }
                            catch (Exception ex)
                            {
                                string json = $"{{\"type\":\"error\",\"message\":\"{ex.Message}\"}}";

                                await ws.SendAsync(
                                    new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)),
                                    WebSocketMessageType.Text,
                                    true,
                                    CancellationToken.None
                                );
                            }
                        }
                        else if (message == "disconnectDB")
                        {
                            currentConnStr = "";

                            var response = JsonConvert.SerializeObject(new
                            {
                                type = "disconnect",
                                message = "Disconnected"
                            });

                            var Sbuffer = Encoding.UTF8.GetBytes(response);
                            await ws.SendAsync(new ArraySegment<byte>(Sbuffer), WebSocketMessageType.Text, true, CancellationToken.None);
                        }
                        if (message == "getStudents")
                        {
                            try
                            {
                                string connStr = "server=localhost;user=root;password=1234;database=loginSight;";

                                List<string> Columns = new List<string>();
                                List<Dictionary<string, string>> rows = new List<Dictionary<string, string>>();

                                using (MySqlConnection conn = new MySqlConnection(connStr))
                                {
                                    conn.Open();

                                    string query = "SELECT * FROM students";

                                    MySqlCommand cmd = new MySqlCommand(query, conn);
                                    MySqlDataReader reader = cmd.ExecuteReader();

                                    //get cloumn names dynsamicallyy
                                    for (int i = 0; i < reader.FieldCount; i++)
                                    {
                                        Columns.Add(reader.GetName(i));
                                    }

                                    //get rows dynamically
                                    while (reader.Read())
                                    {
                                        var row = new Dictionary<string, string>();
                                        foreach (var col in Columns)
                                        {
                                            row[col] = reader[col].ToString();
                                        }
                                        rows.Add(row);
                                    }
                                }

                                var response = new
                                {
                                    type = "studentData",
                                    Columns = Columns,
                                    data = rows
                                };

                                string json = JsonConvert.SerializeObject(response);

                                await ws.SendAsync(
                                    new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)),
                                    WebSocketMessageType.Text,
                                    true,
                                    CancellationToken.None
                                );
                            }
                            catch (Exception ex)
                            {
                                string json = $"{{\"type\":\"error\",\"message\":\"{ex.Message}\"}}";

                                await ws.SendAsync(
                                    new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)),
                                    WebSocketMessageType.Text,
                                    true,
                                    CancellationToken.None
                                );
                            }
                        }

                        if (message.Contains("\"type\":\"getStudentData\""))
                        {
                            try
                            {
                                string File_Name = null;
                                var key = "\"file\":\"";
                                int index = message.IndexOf(key);
                                if (index >= 0)
                                {
                                    int start = index + key.Length;
                                    int end = message.IndexOf("\"", start);
                                    File_Name = message.Substring(start, end - start);
                                }

                                if (string.IsNullOrEmpty(File_Name)) return;

                                string fullPath = Path.Combine(databaseFolder, File_Name);
                                if (!File.Exists(fullPath)) return;

                                var lines = await Task.Run(() => File.ReadAllLines(fullPath));

                                // Build JSON properly
                                string json = "{\"type\":\"studentTableData\",\"data\":[";
                                for (int i = 0; i < lines.Length; i++)
                                {
                                    var values = lines[i].Split(',');
                                    string row = "[";
                                    for (int j = 0; j < values.Length; j++)
                                    {
                                        row += "\"" + EscapeJson(values[j]) + "\"";
                                        if (j < values.Length - 1) row += ",";
                                    }
                                    row += "]";
                                    json += row;
                                    if (i < lines.Length - 1) json += ",";
                                }
                                json += "]}";

                                var jsonBytes = Encoding.UTF8.GetBytes(json);
                                await ws.SendAsync(
                                    new ArraySegment<byte>(jsonBytes),
                                    WebSocketMessageType.Text,
                                    true,
                                    CancellationToken.None
                                );
                            }
                            catch (Exception ex)
                            {
                                Log("Database Error: " + ex.Message);
                            }
                        }
                        else if (message.StartsWith("getFiles|"))
                        {
                            var parts = message.Split('|');
                            if (parts.Length >= 2)
                            {
                                string targetDate = parts[1];
                                var files = GetLogFilesByDate(targetDate);
                                string json = $"{{\"type\":\"fileList\",\"files\":[{string.Join(",", files.Select(f => $"\"{f}\""))}]}}";
                                await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)), WebSocketMessageType.Text, true, CancellationToken.None);
                            }
                        }

                        else if (message.StartsWith("getTimes|"))
                        {
                            var parts = message.Split('|');
                            if (parts.Length == 2)
                            {
                                string date = parts[1];
                                var times = GetTimesByDate(date);

                                string json = $"{{\"type\":\"timeList\",\"times\":[{string.Join(",", times.Select(t => $"\"{t}\""))}]}}";
                                await ws.SendAsync(
                                    new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)),
                                    WebSocketMessageType.Text, true, CancellationToken.None);
                            }

                        }
                        else if (message.StartsWith("getFileByTime|"))
                        {
                            var parts = message.Split('|');
                            if (parts.Length == 3)
                            {
                                string date = parts[1];
                                string time = parts[2];

                                var files = GetFileByDateTime(date, time);
                                string json = $"{{\"type\":\"fileList\",\"files\":[{string.Join(",", files.Select(f => $"\"{f}\""))}]}}";
                                await ws.SendAsync(
                                    new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)),
                                    WebSocketMessageType.Text, true, CancellationToken.None);
                            }
                        }
                        else if (message == "getFileList")
                        {
                            var files = GetLogFiles();
                            string json = $"{{\"type\":\"fileList\",\"files\":[{string.Join(",", files.Select(f => $"\"{f}\""))}]}}";
                            await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)), WebSocketMessageType.Text, true, CancellationToken.None);
                        }
                        else if (message.StartsWith("fetchHistory|"))
                        {
                            var parts = message.Split('|');
                            if (parts.Length == 4)
                            {
                                string date = parts[1];
                                string time = parts[2];
                                string file = parts[3];
                                var historyData = FetchHistory(date, time, file);
                                string json = $"{{\"type\":\"history\",\"data\":[{string.Join(",", historyData.Select(d => $"\"{d.Replace("\"", "\\\"")}\""))}]}}";
                                await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)), WebSocketMessageType.Text, true, CancellationToken.None);
                            }
                        }


                        else if (message == "getCurrentLog")
                        {
                            var lines = liveSessionLogs
                                        .Split(new[] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries);

                            foreach (var line in lines)
                            {
                                string escaped = line.Replace("\\", "\\\\")
                                                     .Replace("\"", "\\\"")
                                                     .Replace("\r", "")
                                                     .Replace("\n", "");

                                string json = $"{{\"type\":\"live\",\"message\":\"{escaped}\"}}";
                                await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)),
                                                   WebSocketMessageType.Text,
                                                   true,
                                                   CancellationToken.None);
                            }
                        }
                        else if (message == "getDB")
                        {
                            var dbData = GetMockDatabaseContent();
                            string json = $"{{\"type\":\"data\",\"content\":[{string.Join(",", dbData.Select(d => $"\"{d.Replace("\"", "\\\"")}\""))}]}}";
                            await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)), WebSocketMessageType.Text, true, CancellationToken.None);
                        }

                        else if (message.StartsWith("getDbTimes|"))
                        {
                            var parts = message.Split('|');
                            string date = parts[1];

                            var times = GetDbTimesByDate(date);

                            string json = $"{{\"type\":\"dbTimeList\",\"times\":[{string.Join(",", times.Select(t => $"\"{t}\""))}]}}";

                            await ws.SendAsync(
                                new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)),
                                WebSocketMessageType.Text,
                                true,
                                CancellationToken.None
                            );
                        }

                        else if (message.StartsWith("getDbFiles|"))
                        {
                            var parts = message.Split('|');

                            string date = parts[1];
                            string time = parts[2];

                            var files = GetDbFilesByDateTime(date, time);

                            Console.WriteLine("Files found: " + files.Count);

                            string json = $"{{\"type\":\"dbFileList\",\"files\":[{string.Join(",", files.Select(f => $"\"{f}\""))}]}}";

                            await ws.SendAsync(
                                new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)),
                                WebSocketMessageType.Text,
                                true,
                                CancellationToken.None
                            );
                        }
                        else if (message == "startServer")
                        {
                            if (serverThread == null || !serverThread.IsAlive)
                            {
                                serverThread = new Thread(StartServer);
                                serverThread.IsBackground = true;
                                serverThread.Start();
                                Log("Server started via WebSocket", isStatus: true, statusValue: "Server started");
                            }
                        }
                        else if (message == "getDatabaseFiles")
                        {
                            //string folders = "C:\\Users\\aryay\\source\\repos\\Server1\\Server1\\bin\\File data";   // database files folder

                            //var files = Directory.GetFiles(folders); // ALL file types

                            //var fileNames = files.Select(Path.GetFileName).ToList();

                            //string json = $"{{\"type\":\"fileList\",\"files\":[{string.Join(",", fileNames.Select(f => $"\"{f}\""))}]}}";

                            //await ws.SendAsync(
                            //    new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)),
                            //    WebSocketMessageType.Text,
                            //    true,
                            //    CancellationToken.None
                            //);

                        }

                        else if (!message.Contains("getStudentData"))
                        {
                            //Log("WebSocket: " + message);
                        }
                    }
                    else if (result.MessageType == WebSocketMessageType.Close)
                    {
                        string json = "{\"type\":\"status\",\"value\":\"disconnected\"}";
                        var buffer2 = Encoding.UTF8.GetBytes(json);
                        var segment = new ArraySegment<byte>(buffer2);
                        await ws.SendAsync(segment, WebSocketMessageType.Text, true, CancellationToken.None);
                        wsClients.Remove(ws);
                        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "", token);
                    }

                }
                catch (Exception ex)
                {
                    Log("WebSocket Client Error: " + ex.Message);
                    wsClients.Remove(ws);
                    break;


                }
            }

        }

        void CreateNewLogFile()
        {
            string timestamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm");
            filePath = Path.Combine(folder, "ServerLog_" + timestamp + ".txt");
        }
        void InitializeLogFile()
        {
            if (!Directory.Exists(folder))
                Directory.CreateDirectory(folder);

            var files = Directory.GetFiles(folder, "ServerLog_*.txt")
                                 .OrderByDescending(f => f)
                                 .ToList();

            if (files.Count > 0)
            {
                filePath = files.First();

                DateTime creationTime = File.GetCreationTime(filePath);

                if ((DateTime.Now - creationTime).TotalHours >= 1)
                {
                    CreateNewLogFile();
                }
            }
            else
            {
                CreateNewLogFile();
            }
        }

        void StartServer()
        {
            try
            {
                IPAddress ip = IPAddress.Parse(serverIp);
                server = new TcpListener(ip, serverPort);
                server.Start();
                isServerRunning = true;
                InitializeLogFile();
                Log("SERVER STARTED at " + ip + ":" + serverPort, isStatus: true, statusValue: "Server started");

                client = server.AcceptTcpClient();
                Log("CLIENT CONNECTED..", isStatus: true, statusValue: "connected");
                ConnectDatabase();

                stream = client.GetStream();
                byte[] buffer = new byte[1024];

                while (isServerRunning)
                {
                    int bytesRead;
                    try
                    {
                        bytesRead = stream.Read(buffer, 0, buffer.Length);
                    }
                    catch
                    {
                        break;
                    }
                    if (bytesRead == 0)
                    {
                        Log("Client disconnected", isStatus: true, statusValue: "disconnected");
                        break;
                    }

                    string message = Encoding.UTF8.GetString(buffer, 0, bytesRead);
                    Log("CLIENT: " + message);
                    // Check if message is already datetime (auto reply)
                    DateTime parsedDate;
                    bool isAutoReply = DateTime.TryParseExact(
                        message,
                        "yyyy-MM-dd HH:mm:ss",
                        null,
                        System.Globalization.DateTimeStyles.None,
                        out parsedDate
                    );
                    if (message == "GET_FILE_LIST")
                    {
                        var files = Directory.GetFiles(databaseFolder, "*.csv")
                                             .Select(Path.GetFileName);

                        string response = string.Join("|", files);

                        byte[] data = Encoding.UTF8.GetBytes(response);
                        stream.Write(data, 0, data.Length);
                    }
                    else if (message.StartsWith("GET_FILE|"))
                    {
                        string fileName = message.Split('|')[1];
                        string fullPath = Path.Combine(databaseFolder, fileName);

                        if (File.Exists(fullPath))
                        {
                            var lines = File.ReadAllLines(fullPath);
                            string response = string.Join("|", lines);

                            byte[] data = Encoding.UTF8.GetBytes(response);
                            stream.Write(data, 0, data.Length);
                        }
                    }
                    // ✅ GET DB TABLE LIST
                    else if (message == "GET_DB_TABLES")
                    {
                        if (string.IsNullOrEmpty(currentConnStr))
                        {
                            string response = "ERROR|Database not connected";
                            byte[] err = Encoding.UTF8.GetBytes(response);
                            stream.Write(err, 0, err.Length);
                            return;
                        }

                        List<string> tables = new List<string>();

                        using (MySqlConnection conn = new MySqlConnection(currentConnStr))
                        {
                            conn.Open();

                            MySqlCommand cmd = new MySqlCommand("SHOW TABLES", conn);
                            MySqlDataReader reader = cmd.ExecuteReader();

                            while (reader.Read())
                            {
                                tables.Add(reader[0].ToString());
                            }

                            reader.Close(); //  important
                        }

                        string res = "TABLES|" + string.Join(",", tables);
                        byte[] data = Encoding.UTF8.GetBytes(res);
                        stream.Write(data, 0, data.Length);
                    }
                    else if (message.StartsWith("GET_TABLE_DATA|"))
                    {
                        string tableName = message.Split('|')[1];

                        if (string.IsNullOrEmpty(currentConnStr))
                        {
                            string response = "ERROR|Database not connected";
                            byte[] data = Encoding.UTF8.GetBytes(response);
                            stream.Write(data, 0, data.Length);
                            return;
                        }

                        List<string> rows = new List<string>();

                        using (MySqlConnection conn = new MySqlConnection(currentConnStr))
                        {
                            conn.Open();

                            string query = $"SELECT * FROM {tableName}";
                            MySqlCommand cmd = new MySqlCommand(query, conn);
                            MySqlDataReader reader = cmd.ExecuteReader();

                            // columns
                            List<string> columns = new List<string>();
                            for (int i = 0; i < reader.FieldCount; i++)
                                columns.Add(reader.GetName(i));

                            rows.Add(string.Join(",", columns));

                            // rows
                            while (reader.Read())
                            {
                                List<string> values = new List<string>();
                                foreach (var col in columns)
                                    values.Add(reader[col].ToString());

                                rows.Add(string.Join(",", values));
                            }
                        }

                        string result = "DATA|" + string.Join("|", rows);

                        byte[] bufferSend = Encoding.UTF8.GetBytes(result);
                        stream.Write(bufferSend, 0, bufferSend.Length);
                    }

                    if (!isAutoReply)
                    {
                        string reply = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                        byte[] data = Encoding.UTF8.GetBytes(reply);
                        stream.Write(data, 0, data.Length);
                        Log("Server: " + reply);
                    }
                    //string message = Encoding.UTF8.GetString(buffer, 0, bytesRead);


                    if (message == "GET_LATEST_FILE")
                    {
                        string latestFile = GetLatestCsvFile(); // CSV or TXT
                        if (!string.IsNullOrEmpty(latestFile))
                        {
                            var lines = File.ReadAllLines(latestFile);

                            // Convert to a single string: rows separated by '|', columns by ','
                            string response = string.Join("|", lines);

                            byte[] data = Encoding.UTF8.GetBytes(response);
                            stream.Write(data, 0, data.Length);
                        }
                    }


                }
            }
            catch (SocketException)
            {
                //Log(ex.Message, isStatus: true, statusValue: "Error");
            }
            catch (Exception ex)
            {
                Log("Server Error:" + ex.Message, isStatus: true, statusValue: "Error");
            }
            finally
            {
                isServerRunning = false;

                rotationTimer?.Stop();
                rotationTimer?.Dispose();

                stream?.Close();
                client?.Close();
                server?.Stop();

                stream = null;
                client = null;
                server = null;
            }
        }
        void LoadCsvFiles()
        {
            if (!Directory.Exists(databaseFolder))
                return;

            var files = Directory.GetFiles(databaseFolder, "*")
                                 .Select(f => Path.GetFileName(f))
                                 .ToList();

            cmbFiles.ItemsSource = null;
            cmbFiles.ItemsSource = files;
        }
        private void send_Click(object sender, RoutedEventArgs e)
        {
            if (client == null || !client.Connected || stream == null)
            {
                MessageBox.Show("Client not connected.");
                return;
            }
            try
            {
                byte[] data = Encoding.UTF8.GetBytes(txtMessage.Text);
                stream.Write(data, 0, data.Length);
                Log("Server: " + txtMessage.Text);
                txtMessage.Clear();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error sending message: " + ex.Message);
                Log("Error sending message: " + ex.Message);
            }
        }

        void Log(string message, bool isStatus = false, string statusValue = "")
        {
            lock (logLock)
            {
                try
                {
                    if (!Directory.Exists(folder))
                        Directory.CreateDirectory(folder);

                    // 1 Hour Check
                    if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
                    {
                        DateTime creationTime = File.GetCreationTime(filePath);

                        if ((DateTime.Now - creationTime).TotalHours >= 1)
                        {
                            CreateNewLogFile();
                        }
                    }

                    string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    string logText = timestamp + " | " + message;
                    liveSessionLogs += logText + Environment.NewLine;

                    if (!string.IsNullOrEmpty(filePath))
                        File.AppendAllText(filePath, logText + Environment.NewLine);

                    Dispatcher.Invoke(() =>
                    {
                        txtLog.AppendText(logText + Environment.NewLine);
                        txtLog.ScrollToEnd();
                    });

                    if (isStatus)
                    {
                        string statusJson = $"{{\"type\":\"status\",\"value\":\"{statusValue}\"}}";
                        BroadcastToWebSockets(statusJson);
                    }

                    string escaped = logText.Replace("\\", "\\\\")
                                            .Replace("\"", "\\\"")
                                            .Replace("\r", "")
                                            .Replace("\n", "");

                    string json = $"{{\"type\":\"live\",\"message\":\"{escaped}\"}}";
                    BroadcastToWebSockets(json);
                }
                catch (Exception ex)
                {
                    Dispatcher.Invoke(() =>
                        MessageBox.Show("Logging error: " + ex.Message));
                }
            }
        }




        async void BroadcastToWebSockets(string message)
        {
            var buffer = Encoding.UTF8.GetBytes(message);
            var segment = new ArraySegment<byte>(buffer);
            foreach (var ws in wsClients.ToArray())
            {
                if (ws.State == WebSocketState.Open)
                {
                    try
                    {
                        await ws.SendAsync(segment, WebSocketMessageType.Text, true, CancellationToken.None);
                    }
                    catch
                    {
                        wsClients.Remove(ws);
                    }
                }
            }
        }

        private void OpenLog_Click(object sender, RoutedEventArgs e)
        {
            if (File.Exists(filePath))
            {
                try
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = filePath,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Failed to open log file: {ex.Message}");
                }
            }
            else
            {
                MessageBox.Show("Log file not found!");
            }
        }

        private void ClearLog(object sender, RoutedEventArgs e)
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

        private void cmbPorts_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
        }

        // Updated Method: GetDbTimesByDate
        // Replace your GetDbTimesByDate method with this:
        List<string> GetDbTimesByDate(string date)
        {
            var times = new List<string>();
            if (!Directory.Exists(databaseFolder))
                return times;

            // Force fresh read from disk
            var files = Directory.GetFiles(databaseFolder);

            foreach (var file in files)
            {
                try
                {
                    DateTime created = File.GetLastWriteTime(file);
                    string fileDate = created.ToString("yyyy-MM-dd");

                    if (fileDate == date)
                    {
                        times.Add(created.ToString("HH:mm:ss"));
                    }
                }
                catch { }
            }

            return times.Distinct().OrderBy(t => t).ToList();
        }
        // Updated Method: GetDbFilesByDateTime
        // Updated Method: GetDbFilesByDateTime (More Flexible)
        List<string> GetDbFilesByDateTime(string date, string time)
        {
            var result = new List<string>();

            // Validate date
            if (!DateTime.TryParseExact(date, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out DateTime targetDate))
            {
                Log("Invalid date format received: " + date);
                return result;
            }

            // Validate time
            DateTime targetTime;

            if (!DateTime.TryParse(time, out targetTime))
            {
                Log("Invalid time format received: " + time);
                return result;
            }

            // Ensure database folder exists
            if (!Directory.Exists(databaseFolder))
            {
                Log("Database folder not found: " + databaseFolder);
                return result;
            }

            var files = Directory.GetFiles(databaseFolder);
            Log($"Searching for files in: {databaseFolder} (Total files: {files.Length})");

            foreach (var file in files)
            {
                try
                {
                    DateTime created = File.GetLastWriteTime(file);
                    string fileName = Path.GetFileName(file);

                    // Check Date Match
                    if (created.Date == targetDate)
                    {
                        // Check Time Match (Allow 1 minute difference)
                        TimeSpan timeDiff = created.TimeOfDay - targetTime.TimeOfDay;
                        if (Math.Abs(timeDiff.TotalMinutes) <= 1)
                        {
                            result.Add(fileName);
                            Log($"Found matching file: {fileName} (Time: {created:HH:mm:ss})");
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log("Error processing file: " + ex.Message);
                }
            }

            return result;
        }

        private List<string> GetLogFiles()
        {
            if (Directory.Exists(folder))
            {
                return Directory.GetFiles(folder, "ServerLog_*.txt")
                                .Select(f => Path.GetFileName(f))
                                .OrderByDescending(f => f)
                                .ToList();
            }
            return new List<string>();
        }

        // New Method: Get files for a specific date
        private List<string> GetLogFilesByDate(string date)
        {
            if (Directory.Exists(folder))
            {
                // Files are named ServerLog_yyyy-MM-dd_HH-mm.txt
                string searchPattern = $"ServerLog_{date}*";
                return Directory.GetFiles(folder, searchPattern)
                                .Select(f => Path.GetFileName(f))
                                .OrderByDescending(f => f)
                                .ToList();
            }
            return new List<string>();
        }

        private List<string> GetTimesByDate(string date)
        {
            var times = new List<string>();
            if (Directory.Exists(folder))
            {
                string pattern = $"ServerLog_{date}_*.txt";
                var files = Directory.GetFiles(folder, pattern);
                foreach (var file in files)
                {
                    string fileName = Path.GetFileNameWithoutExtension(file);

                    var parts = fileName.Split('_');
                    if (parts.Length == 3)
                    {
                        times.Add(parts[2]);//HH-mm
                    }
                }
                times = times.OrderByDescending(t => t).ToList();
            }
            return times;
        }

        private List<string> GetFileByDateTime(string date, string time)
        {
            var result = new List<string>();
            if (Directory.Exists(folder))
            {
                string pattern = $"ServerLog_{date}_{time}.txt";
                var files = Directory.GetFiles(folder, pattern);

                foreach (var file in files)
                {
                    result.Add(Path.GetFileName(file));
                }
            }
            return result;
        }
        private string GetLatestCsvFile()
        {
            if (!Directory.Exists(databaseFolder))
                return null;

            var files = Directory.GetFiles(databaseFolder, "*.csv");

            if (files.Length == 0)
                return null;

            var latestFile = files
                .OrderByDescending(f => File.GetLastWriteTime(f))
                .First();

            return latestFile;
        }

        private List<string> FetchHistory(string date, string time, string file)
        {
            var data = new List<string>();
            try
            {
                string filePath = Path.Combine(folder, file);
                if (File.Exists(filePath))
                {
                    var lines = File.ReadAllLines(filePath);
                    DateTime targetDateTime;
                    if (DateTime.TryParse($"{date} {time}", out targetDateTime))
                    {
                        foreach (var line in lines)
                        {
                            var parts = line.Split(new[] { " | " }, 2, StringSplitOptions.None);
                            if (parts.Length == 2)
                            {
                                DateTime lineDateTime;
                                if (DateTime.TryParse(parts[0], out lineDateTime))
                                {
                                    if (lineDateTime >= targetDateTime)
                                    {
                                        data.Add(line);
                                    }
                                }
                            }
                        }
                    }
                    else
                    {
                        data.Add("Invalid date/time format.");
                    }
                }
                else
                {
                    data.Add("File not found: " + file);
                }
            }
            catch (Exception ex)
            {
                data.Add($"Error fetching history: {ex.Message}");
            }
            return data;
        }

        private List<string> GetMockDatabaseContent()
        {
            var data = new List<string>();
            try
            {
                if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
                {
                    var lines = File.ReadAllLines(filePath);
                    // Return last 100 lines
                    int start = Math.Max(0, lines.Length - 100);
                    for (int i = start; i < lines.Length; i++)
                    {
                        data.Add(lines[i]);
                    }
                }
                else
                {
                    data.Add("No log file available.");
                }
            }
            catch (Exception ex)
            {
                data.Add($"Error fetching mock DB content: {ex.Message}");
            }
            return data;
        }
        //Fetch data Read CSV
        // Updated Method: ReadStudentCsv (With Better Error Handling)
        private List<List<string>> ReadStudentCsv()
        {
            // Check multiple possible paths
            string[] possiblePaths = new string[]
            {
        @"C:\Users\aryay\source\repos\Server1\Server1\bin\File data\data.csv",
        @"C:\Users\aryay\source\repos\Server1\Server1\bin\File data\Student.csv",
        Path.Combine(databaseFolder, "data.csv"),
        Path.Combine(databaseFolder, "Student.csv")
            };

            string filePath = null;
            foreach (var path in possiblePaths)
            {
                if (File.Exists(path))
                {
                    filePath = path;
                    break;
                }
            }

            if (string.IsNullOrEmpty(filePath))
            {
                Log("CSV file not found in any of the expected paths.");
                return new List<List<string>>();
            }

            var records = new List<List<string>>();
            try
            {
                var lines = File.ReadAllLines(filePath);
                Log($"CSV file found: {filePath}, Total lines: {lines.Length}");

                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    records.Add(line.Split(',').ToList());
                }

                Log($"CSV data loaded: {records.Count} rows found.");
            }
            catch (Exception ex)
            {
                Log($"Error reading CSV file: {ex.Message}");
            }

            return records;
        }

        public List<Student> ReadCsvFile(string folderPath)
        {
            var students = new List<Student>();
            var lines = File.ReadAllLines(folderPath);

            foreach (var line in lines.Skip(1))
            {
                var values = line.Split(',');

                students.Add(new Student
                {
                    SrNo = values[0],
                    Name = values[1],
                    Age = values[2],
                    College = values[3]
                });
            }

            return students;
        }
        private DataTable ReadCsvToDataTable(string filePath)
        {
            var table = new DataTable();
            var lines = File.ReadAllLines(filePath);

            if (lines.Length == 0) return table;

            // Auto detect delimiter
            char delimiter = lines[0].Contains(";") ? ';' : ',';

            var headers = lines[0].Split(delimiter);
            foreach (var header in headers)
                table.Columns.Add(header);

            foreach (var line in lines.Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line)) continue;

                var values = line.Split(delimiter);

                // Ensure row has same number of columns
                while (values.Length < headers.Length)
                    values = values.Append("").ToArray();

                table.Rows.Add(values);
            }

            return table;
        }
        protected override void OnClosed(EventArgs e)
        {
            cts.Cancel();
            wsListener?.Stop();
            rotationTimer?.Stop();
            rotationTimer?.Dispose();
            base.OnClosed(e);
        }
        void LoadDatabaseTables()
        {
            if (string.IsNullOrEmpty(currentConnStr))
                return;

            try
            {
                List<string> tables = new List<string>();

                using (MySqlConnection conn = new MySqlConnection(currentConnStr))
                {
                    conn.Open();

                    MySqlCommand cmd = new MySqlCommand("SHOW TABLES", conn);
                    MySqlDataReader reader = cmd.ExecuteReader();

                    while (reader.Read())
                    {
                        tables.Add(reader.GetString(0));
                    }
                }

                Dispatcher.Invoke(() =>
                {
                    cmbDBFiles.ItemsSource = null;
                    cmbDBFiles.ItemsSource = tables; // correct dropdown
                });
            }
            catch (Exception ex)
            {
                Log("Error loading DB tables: " + ex.Message);
            }
        }
        private void FetchData_Click(object sender, RoutedEventArgs e)
        {



            if (cmbFiles.SelectedItem == null)
            {
                MessageBox.Show("Please select a file!");
                return;
            }

            string selectedFile = cmbFiles.SelectedItem.ToString();
            string fullPath = Path.Combine(databaseFolder, selectedFile);

            if (!File.Exists(fullPath))
            {
                MessageBox.Show("File not found!");
                return;
            }

            var table = ReadCsvToDataTable(fullPath);

            if (studentWindow == null || !studentWindow.IsVisible)
            {
                studentWindow = new StudentTableWindow();
                studentWindow.Show();
            }

            studentWindow.LoadTable(table);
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

        private void btnGetAllData_Click(object sender, RoutedEventArgs e)
        {

            if (cmbDBFiles.SelectedItem == null)
            {
                MessageBox.Show("Please select a table!");
                return;
            }

            string tableName = cmbDBFiles.SelectedItem.ToString();

            if (string.IsNullOrEmpty(currentConnStr))
            {
                MessageBox.Show("Database not connected!");
                return;
            }

            try
            {
                DataTable table = new DataTable();

                using (MySqlConnection conn = new MySqlConnection(currentConnStr))
                {
                    conn.Open();

                    string query = $"SELECT * FROM {tableName}";
                    MySqlDataAdapter adapter = new MySqlDataAdapter(query, conn);
                    adapter.Fill(table);
                }

                if (studentWindow == null || !studentWindow.IsVisible)
                {
                    studentWindow = new StudentTableWindow();
                    studentWindow.Show();
                }

                studentWindow.LoadTable(table);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error: " + ex.Message);
            }

        }

        private void Refresh_click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Save selected table
                string selectedTable = cmbDBFiles.SelectedItem?.ToString();

                // Reload data
                LoadCsvFiles();

                if (string.IsNullOrEmpty(currentConnStr))
                {
                    MessageBox.Show("Database not connected!");
                    return;
                }

                LoadDatabaseTables();

                // Restore selection
                if (!string.IsNullOrEmpty(selectedTable))
                {
                    cmbDBFiles.SelectedItem = selectedTable;
                }

                // Now fetch data
                if (cmbDBFiles.SelectedItem != null)
                {
                    string tableName = cmbDBFiles.SelectedItem.ToString();

                    DataTable table = new DataTable();

                    using (MySqlConnection conn = new MySqlConnection(currentConnStr))
                    {
                        conn.Open();
                        string query = $"SELECT * FROM {tableName}";
                        MySqlDataAdapter adapter = new MySqlDataAdapter(query, conn);
                        adapter.Fill(table);
                    }

                    if (studentWindow == null || !studentWindow.IsVisible)
                    {
                        studentWindow = new StudentTableWindow();
                        studentWindow.Show();
                    }

                    studentWindow.LoadTable(table);
                }

                Log("Data refreshed successfully");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Refresh error: " + ex.Message);
            }
        }
    }
}



