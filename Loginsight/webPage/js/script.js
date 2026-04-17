
        // function fetchStudentData() {
        //     ws.send(JSON.stringify({
        //         type: "getStudentData"
        //     }));
        //     //ws.send("getStudentData");
        // }
        function fetchStudentData() {
    // Get the selected file from the dropdown
    const file = document.getElementById("dbFileSelect").value;

    if (!file) {
        alert("Please select a file first");
        return;
    }

    // Send the selected file name to the server
    if (ws && ws.readyState === WebSocket.OPEN) {
        ws.send(JSON.stringify({
            type: "getStudentData",
            file: file   // <-- important, send selected file
        }));
    } else {
        alert("WebSocket not connected");
    }
}



        let timePickerInstance
        document.addEventListener("DOMContentLoaded", function () {
            document.getElementById("fetchBtn").addEventListener("click", function () {
                if (ws && ws.readyState === WebSocket.OPEN) {
                    ws.send(JSON.stringify({
                        type: "getStudentData"
                    }));

                } else {
                    alert("WebSocket not connected");
                }
            });
            timePickerInstance = flatpickr("#timePicker", {
                enableTime: true,
                noCalendar: true,
                dateFormat: "h:i K"
            });

        });

        let ws;
        let lastSelectedFile = "";
        //let connectInterval;
        let wasConnected = false;

        function toggleMenu() {
            // document.getElementById("leftPanel").classList.toggle("hidden");


            if (document.getElementById("history").classList.contains("active")) {

                document.getElementById("leftPanelHistory").classList.toggle("hidden");

            }

            if (document.getElementById("data").classList.contains("active")) {

                document.getElementById("leftPanelDatabase").classList.toggle("hidden");

            }
        }


        function switchTab(tab) {
            const historyPanel = document.getElementById("leftPanelHistory");
            const dbPanel = document.getElementById("leftPanelDatabase");
            const menu = document.getElementById("menuBtn");

            document.getElementById("liveTab").classList.remove("active");
            document.getElementById("historyTab").classList.remove("active");
            document.getElementById("dataTab").classList.remove("active");
            document.getElementById("live").classList.remove("active");
            document.getElementById("history").classList.remove("active");
            document.getElementById("data").classList.remove("active");


            //const menu = document.getElementById("menuBtn");
            //const panel = document.getElementById("leftPanel");

            if (tab === "live") {
                document.getElementById("liveTab").classList.add("active");
                document.getElementById("live").classList.add("active");
                menu.style.display = "none";
                historyPanel.classList.add("hidden"); // Hide panel
                dbPanel.classList.add("hidden");
                historyFetch.style.display = "none";
                fetchBtn.style.display = "none";

                if (ws && ws.readyState === WebSocket.OPEN) {
                    const liveDiv = document.getElementById("live");
                    liveDiv.innerHTML = "";
                    liveDiv.dataset.empty = "true";
                    ws.send("getCurrentLog");
                }
            } else if (tab === "history") {
                document.getElementById("historyTab").classList.add("active");
                document.getElementById("history").classList.add("active");
                menu.style.display = "block"; // Show menu icon
                historyPanel.classList.add("hidden"); // Keep panel hidden by default
                historyFetch.style.display = "block";
                fetchBtn.style.display = "none";
                dbPanel.classList.add("hidden");

                // Initialize date picker with today
                const dateInput = document.getElementById("dateInput");
                if (!dateInput.value) {
                    dateInput.valueAsDate = new Date();
                }
            } else if (tab === "data") {
                document.getElementById("dataTab").classList.add("active");
                document.getElementById("data").classList.add("active");
                menu.style.display = "block";
                historyPanel.classList.add("hidden"); // Hide panel
                dbPanel.classList.add("hidden");
                historyFetch.style.display = "none";
                fetchBtn.style.display = "inline-block";

                if (ws && ws.readyState === WebSocket.OPEN) {
                    ws.send("getDB");
                }
            }
        }
        document.getElementById("dateInput").addEventListener("change", function () {

            const selectedDate = this.value;

            if (ws && ws.readyState === WebSocket.OPEN && selectedDate) {
                ws.send("getFiles|" + selectedDate);
            }
        });
        // Event Listener: When Date is Selected -> Fetch Files for that Date
        document.getElementById("fileSelect").addEventListener("change", function () {

            const fullValue = this.value;
            if (!fullValue) return;

            console.log("Full value:", fullValue);

            // Extract only file name (remove path if any)
            const fileName = fullValue.split(/[\\/]/).pop();

            console.log("File name:", fileName);

            // Match time pattern _HH-MM before .txt
            const match = fileName.match(/_(\d{2})-(\d{2})\.txt$/);

            if (!match) {
                console.log("Time pattern not found");
                return;
            }

            const hour = parseInt(match[1]);
            const minute = parseInt(match[2]);

            console.log("Extracted:", hour, minute);

            const dateObj = new Date();
            dateObj.setHours(hour);
            dateObj.setMinutes(minute);
            dateObj.setSeconds(0);

            if (timePickerInstance) {
                timePickerInstance.setDate(dateObj, true);
            }

            //fetchHistory();
        });

        document.getElementById("timeSelect").addEventListener("change", function () {

            const selectedTime = this.value;
            const fileSelect = document.getElementById("fileSelect");

            fileSelect.innerHTML = '<option value="">Select a file</option>';

            if (selectedTime && window.fileTimeMap[selectedTime]) {

                const fileName = window.fileTimeMap[selectedTime];

                const option = document.createElement("option");
                option.value = fileName;
                option.textContent = fileName;
                fileSelect.appendChild(option);

                fileSelect.value = fileName;

                //auto fetch history
                ///fetchHistory();
            }

        });

        document.getElementById("fetchBtn").addEventListener("click", function () {
            ws.send(JSON.stringify({
                type: "getStudentData"
            }));
        });
        document.querySelectorAll(".tab").forEach(tab => {
            tab.addEventListener("click", function () {
                const fetchBtn = document.getElementById("fetchBtn");
                if (this.id === "dataTab") {
                    fetchBtn.style.display = "inline-block";

                } else {
                    fetchBtn.style.display = "none";
                }
            });
        });

        function fetchHistory() {
            const date = document.getElementById("dateInput").value;
            const time = document.getElementById("timeSelect").value.replace("-", ":"); const file = document.getElementById("fileSelect").value;

            if (date && time && file) {
                if (ws && ws.readyState === WebSocket.OPEN) {
                    ws.send("fetchHistory|" + date + "|" + time + "|" + file);
                } else {
                    alert("Not connected to server.");
                }
            } else {
                if (!date) alert("Please select a date");
                else if (!time) alert("Please select a time");
                else if (!file) alert("Please wait for files to load or select a file");
            }
        }
       // Replace the existing dbDateInput event listener with this:
document.getElementById("dbDateInput").addEventListener("change", function () {
    const date = this.value;

    // Ensure date is not empty
    if (!date) return;

    // Optional: Validate format (should be yyyy-MM-dd)
    if (!/^\d{4}-\d{2}-\d{2}$/.test(date)) {
        alert("Invalid date format");
        return;
    }

    if (ws && ws.readyState === WebSocket.OPEN) {
        // Send the full date string
        ws.send("getDbTimes|" + date);
    }
});
       // Update this event listener in your HTML/JS file
document.getElementById("dbTimeSelect").addEventListener("change", function () {
    const date = document.getElementById("dbDateInput").value;
    const time = this.value;

    // Clear previous file options
    const dbFileSelect = document.getElementById("dbFileSelect");
    dbFileSelect.innerHTML = '<option value="">Select a file</option>';

    if (date && time && ws && ws.readyState === WebSocket.OPEN) {
        // Send request to get files for this date and time
        ws.send("getDbFiles|" + date + "|" + time);
    }
});

        function connectDB() {
            if (ws && ws.readyState === WebSocket.OPEN) {
                ws.send("getDB");
            } else {
                alert("Not connected to server.");
            }
        }

        function startServer() {
            if (ws && ws.readyState === WebSocket.OPEN) {
                return;
            }

            ws = new WebSocket("ws://localhost:8080/");
            const statusDiv = document.querySelector(".status");
            const liveDiv = document.getElementById("live");

            ws.onopen = () => {
                // clearInterval(connectInterval);
                //wasConnected = true;
                statusDiv.textContent = "Status : Connected";
                statusDiv.classList.remove("disconnected", "unknown");
                statusDiv.classList.add("connected");
                // ws.send("startServer");

                //clear and reload full current log
                liveDiv.innerHTML = "";
                liveDiv.dataset.empty = "true";

                //ws.send("getFileList");
                ws.send("getCurrentLog");
            };

            ws.onmessage = (e) => {
                console.log("Received message:", e.data);
                try {
                    const data = JSON.parse(e.data);
                    if (data.type === "dbTimeList") {

                        const timeSelect = document.getElementById("dbTimeSelect");
                        timeSelect.innerHTML = '<option value="">Select Time</option>';

                        data.times.forEach(t => {

                            const option = document.createElement("option");
                            option.value = t;
                            option.textContent = t;

                            timeSelect.appendChild(option);
                        });
                    }

                    if (data.type === "dbFileList") {
    const fileSelect = document.getElementById("dbFileSelect");
    fileSelect.innerHTML = '<option value="">Select a file</option>'; // reset

    data.files.forEach(f => {
        const option = document.createElement("option");
        option.value = f;         // the actual file name
        option.textContent = f;   // display name
        fileSelect.appendChild(option);
    });
}

                    if (data.type === "live") {
                        if (liveDiv.dataset.empty !== "false") {
                            liveDiv.innerHTML = "";
                            liveDiv.dataset.empty = "false";
                        }
                        liveDiv.innerHTML += `<div class="live-message">${data.message}</div>`;
                        liveDiv.scrollTop = liveDiv.scrollHeight;

                        const dataDiv = document.getElementById("data");
                        if (dataDiv.classList.contains("active")) {
                            dataDiv.innerHTML += `<div class="live-message">${data.message}</div>`;
                            dataDiv.scrollTop = dataDiv.scrollHeight;
                        }
                    }
                    else if (data.type === "status") {
                        if (data.value === "Server started") {
                            statusDiv.textContent = "Status : Connected";
                            statusDiv.classList.remove("disconnected", "unknown");
                            statusDiv.classList.add("connected");

                        } else if (data.value === "connected") {
                            statusDiv.textContent = "Status : Connected";
                            statusDiv.classList.remove("disconnected", "unknown");
                            statusDiv.classList.add("connected");

                        } else if (data.value === "disconnected") {
                            statusDiv.textContent = "Status : Disconnected";
                            statusDiv.classList.remove("connected", "unknown");
                            statusDiv.classList.add("disconnected");
                        } else if (data.value === "Server stopped") {
                            statusDiv.textContent = "Status : Disconnected";
                            statusDiv.classList.remove("connected", "unknown");
                            statusDiv.classList.add("disconnected");
                        } else if (data.value === "Error") {
                            statusDiv.textContent = "Status : Disconnected";
                            statusDiv.classList.remove("connected", "unknown");
                            statusDiv.classList.add("disconnected");
                        }

                    }

                    else if (data.type === "fileList") {

                        const timeSelect = document.getElementById("timeSelect");
                        const fileSelect = document.getElementById("fileSelect");

                        timeSelect.innerHTML = '<option value="">Select Time</option>';
                        fileSelect.innerHTML = '<option value="">Select a file</option>';

                        if (data.files && data.files.length > 0) {

                            let timeMap = {};

                            data.files.forEach(file => {

                                const match = file.match(/_(\d{2}-\d{2})\.txt$/);

                                if (match) {
                                    const time = match[1]; // HH-mm
                                    timeMap[time] = file; // store mapping
                                }
                            });

                            Object.keys(timeMap)
                                .sort()
                                .reverse()
                                .forEach(time => {
                                    const option = document.createElement("option");
                                    option.value = time;
                                    option.textContent = time.replace("-", ":");
                                    timeSelect.appendChild(option);
                                });

                            // Store mapping globally
                            window.fileTimeMap = timeMap;
                        }
                    }
                    else if (data.type === "history") {
                        const historyDiv = document.getElementById("history");
                        historyDiv.innerHTML = "";

                        if (data.data && data.data.length > 0) {
                            data.data.forEach(line => {
                                const div = document.createElement("div");
                                div.className = "live-message";
                                div.textContent = line;
                                historyDiv.appendChild(div);
                            });
                            historyDiv.scrollTop = historyDiv.scrollHeight;
                        } else {
                            historyDiv.textContent = "No history found for selected time.";
                        }
                    }
                    else if (data.type === "data") {
                        const dataDiv = document.getElementById("data");
                        dataDiv.innerHTML = "";

                        if (data.content && data.content.length > 0) {
                            // data.content.forEach(line => {
                            //     const div = document.createElement("div");
                            //     div.className = "live-message";
                            //     div.textContent = line;
                            //     dataDiv.appendChild(div);
                            //});
                            dataDiv.textContent = "No database content found.";

                            // dataDiv.scrollTop = dataDiv.scrollHeight;
                        } else {
                            dataDiv.textContent = "No database content found.";
                        }
                    }



                   else if (data.type === "studentTableData") {
    let container = document.getElementById("data");
    container.innerHTML = "";

    let table = document.createElement("table");
    table.border = "1";
    table.style.borderCollapse = "collapse";
    table.style.width = "100%";

    let thead = document.createElement("thead");
    let tbody = document.createElement("tbody");

    let headerRow = document.createElement("tr");

    data.data[0].forEach(function (col) {
        let th = document.createElement("th");
        th.innerText = col;
        headerRow.appendChild(th);
    });
    thead.appendChild(headerRow);

    for (let i = 1; i < data.data.length; i++) {
        let tr = document.createElement("tr");
        data.data[i].forEach(function (col) {
            let td = document.createElement("td");
            td.innerText = col;
            tr.appendChild(td);
        });
        tbody.appendChild(tr);
    }

    table.appendChild(thead);
    table.appendChild(tbody);

    container.appendChild(table);
}
                  
                    
                    // const modal = document.getElementById("dataModal");
                    // const tbody = document.querySelector("#popupTable tbody");

                    // tbody.innerHTML = "";

                    // if (data.data && data.data.length > 0) {

                    //     data.data.forEach(row => {

                    //         const tr = document.createElement("tr");

                    //         row.forEach(cell => {
                    //             const td = document.createElement("td");
                    //             td.textContent = cell;
                    //             tr.appendChild(td);
                    //         });

                    //         tbody.appendChild(tr);
                    //     });

                    //     modal.style.display = "block"; // Show popup

                    // else {
                    //     alert("No data found in CSV file");
                    // }

                    //}
                    // else if(data.type=="getStudentData")
                    // {
                    //     var records=ReadStudentCsv();
                    //     BrodcastToWebUI(new
                    //     {
                    //         type = "studentTableData",
                    //         data=records
                    //     });
                    // }
                } catch (err) {
                    console.error("Failed to parse message:", err);
                }
            };

            ws.onclose = () => {
                if (wasConnected) {
                    const statusDiv = document.querySelector(".status");
                    statusDiv.textContent = "Status : Disconnected";
                    statusDiv.classList.remove("connected", "unknown");
                    statusDiv.classList.add("disconnected");
                }
                // } else {
                //     const statusDiv = document.querySelector(".status");
                //     statusDiv.textContent = "Status : Unknown";
                //     statusDiv.classList.remove("connected", "disconnected");
                //     statusDiv.classList.add("unknown");
                // }
            };

            ws.onerror = (err) => {
                const statusDiv = document.querySelector(".status");
                statusDiv.textContent = "Status : Unknown";
                statusDiv.classList.remove("connected", "disconnected");
                statusDiv.classList.add("unknown");
                console.error("WebSocket error:", err);
            };
        }

        function stopServer() {
            if (ws && ws.readyState === WebSocket.OPEN) {
                ws.close();
            }
            //clearInterval(connectInterval);
            const statusDiv = document.querySelector(".status");
            statusDiv.textContent = "Status : Disconnected";
            statusDiv.classList.remove("connected", "Unknown");

            statusDiv.classList.add("disconnected");
            // const liveDiv = document.getElementById("live");
            // liveDiv.innerHTML = "Live messages will appear here";
            // liveDiv.dataset.empty = "true";
        }
        function closeModal() {
            document.getElementById("dataModal").style.display = "none";
        }
        function clearActiveTab() {

    const confirmClear = confirm("Are you sure you want to clear this tab data?");

    if (!confirmClear) {
        return; // user pressed Cancel
    }

    if (document.getElementById("live").classList.contains("active")) {
        const liveDiv = document.getElementById("live");
        liveDiv.innerHTML = "Live messages will appear here";
        liveDiv.dataset.empty = "true";
    }

    else if (document.getElementById("history").classList.contains("active")) {
        const historyDiv = document.getElementById("history");
        historyDiv.innerHTML = "";
    }

    else if (document.getElementById("data").classList.contains("active")) {
        const dataDiv = document.getElementById("data");
        dataDiv.innerHTML = "";
    }
}