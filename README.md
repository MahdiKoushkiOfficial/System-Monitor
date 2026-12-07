# System Monitor

A desktop system monitoring application built with C# and WPF.

System Monitor shows live CPU, RAM, disk, and network usage, lets users open a live chart for each resource, lists the most active processes, and displays detailed hardware specifications with a modern desktop interface and dark and light modes.

## Download

Download the latest installer from the [Releases page](https://github.com/MahdiKoushkiOfficial/System-Monitor/releases/latest).

Requires Windows with .NET Framework 4.5 or higher.

## Demo

![System Monitor Demo](SystemMonitor/Assets/gifs/demo.gif)

# Screenshots

## System Usage (Dark Mode)

![System Usage Dark Mode](SystemMonitor/Assets/screenshots/system-usage-dark.png)

## System Usage (Light Mode)

![System Usage Light Mode](SystemMonitor/Assets/screenshots/system-usage-light.png)

## CPU Usage Chart

![CPU Usage Chart](SystemMonitor/Assets/screenshots/cpu-usage-chart.png)

## RAM Usage Chart

![RAM Usage Chart](SystemMonitor/Assets/screenshots/ram-usage-chart.png)

## Disk Usage Chart

![Disk Usage Chart](SystemMonitor/Assets/screenshots/disk-usage-chart.png)

## Network Usage Chart

![Network Usage Chart](SystemMonitor/Assets/screenshots/network-usage-chart.png)

## System Specifications

![System Specifications](SystemMonitor/Assets/screenshots/system-specifications.png)


## Features

- Live system usage dashboard updated every second
- Display usage for:
  - CPU
  - RAM
  - Disk (active time, used space, read and write speed)
  - Network (download and upload speed)
- Click any resource card to open its live chart
- Smooth line charts showing the last 60 seconds
- Peak and average statistics under each chart
- Process list showing the top 5 or top 10 processes by memory usage
- System Specifications page:
  - CPU (cores, threads, clock speed, cache)
  - Memory (type, speed, capacity, modules)
  - GPU (name, VRAM, driver)
  - Storage (capacity, SSD / HDD, NVMe / SATA)
  - Network adapters (connection type, speed, IPv4)
- Dark and light mode support
- Smooth page transitions and animated numbers and bars
- Icons that follow the current theme color
- No XAML and no external libraries
- Clean and modular project structure


## Technologies

- C# 5
- .NET Framework 4.5
- WPF (UI built entirely in code)
- WMI (System.Management)
- Windows API (kernel32 and PDH performance counters)
- Visual Studio 2012


## Project Structure

```text
System-Monitor/
│
├── SystemMonitor/
│   ├── Assets/
│   │   ├── gifs/
│   │   ├── Icons/
│   │   ├── screenshots/
│   │   └── app.ico
│   │
│   ├── Properties/
│   │   ├── AssemblyInfo.cs
│   │   ├── Resources.Designer.cs
│   │   ├── Resources.resx
│   │   ├── Settings.Designer.cs
│   │   └── Settings.settings
│   │
│   ├── App.config
│   ├── Controls.cs
│   ├── Helpers.cs
│   ├── LineChart.cs
│   ├── MainWindow.cs
│   ├── Pages.cs
│   ├── Program.cs
│   ├── SpecsLoader.cs
│   ├── System-Monitor.csproj
│   └── SystemSampler.cs
│
├── README.md
├── System-Monitor.sln
└── .gitignore
```


## Installation

Requirements:

- Windows
- .NET Framework 4.5 or newer
- Visual Studio 2012 or newer

Clone the repository:

```bash
git clone https://github.com/your-username/System-Monitor.git
```

Go to the project folder:

```bash
cd System-Monitor
```

Open the solution in Visual Studio:

```text
System-Monitor.sln
```

Make sure the project has a reference to `System.Management`.

Build the solution:

```text
Build > Rebuild Solution
```

Run the application:

```text
Debug > Start Debugging (F5)
```

The built application is also available at:

```text
SystemMonitor\bin\Debug\System-Monitor.exe
```


## Data Sources

System Monitor reads live system information from:

- Windows API (CPU times and physical memory)
- PDH performance counters (disk active time, read speed, write speed)
- Network interface statistics (download and upload speed)
- Running processes (CPU and memory usage)
- WMI and the Windows registry (hardware specifications)


## Data Storage

System Monitor does not save any data to disk.

The last 60 seconds of usage history are kept in memory only and are used to draw the live charts.


## Future Improvements

Possible future improvements:

- Per-core CPU usage
- GPU usage and temperature
- Remembering the selected theme
- Process search and sorting
- Adjustable refresh rate
- System tray support
- Packaging as an installer


## License

This project is created for learning and portfolio purposes.
