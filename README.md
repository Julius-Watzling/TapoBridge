# TapoBridge

**Connect compatible IP cameras to Windows and use them as webcam sources.**

TapoBridge is an open-source project designed to make compatible TP-Link Tapo cameras accessible as webcam sources on Windows.

The goal is to allow users to use their cameras with applications such as Discord, Microsoft Teams and OBS without having to keep a separate video player open.

> **Status: Early Development**
>
> TapoBridge is currently in its early development stage. Camera discovery and RTSP connection testing are being developed. Virtual webcam integration is not implemented yet.

---

## Features

### Currently implemented

- [x] Command-line interface
- [x] ONVIF camera discovery
- [x] Automatic network camera scanning
- [x] Manual camera IP address input
- [x] Camera selection
- [x] Camera Account credential input
- [x] RTSP stream connection and preview
- [x] Arrow-key pan/tilt control for ONVIF-compatible PTZ cameras
- [x] Save camera configurations
- [x] Reconnect automatically after connection loss

### Planned

- [ ] Automatic camera configuration
- [ ] Windows virtual webcam integration
- [ ] Compatibility with Discord, Teams and OBS
- [ ] Graphical user interface
- [ ] Support for additional camera manufacturers

---

## Requirements

- Windows 10 or Windows 11 (64-bit)
- A compatible IP camera
- Camera and computer connected to the same local network
- ONVIF or RTSP support, depending on the camera
- Camera Account credentials for authenticated RTSP streams

**Development requirements:**

- .NET SDK
- Visual Studio 2022 or newer
- NuGet package support

---

## Getting Started

### Option 1: Download a release

1. Open the [Releases](https://github.com/Julius-Watzling/TapoBridge/releases) page.
2. Download the latest Windows release.
3. Extract the downloaded archive.
4. Start `TapoBridge.Console.exe`.
5. Follow the onboarding instructions.

*Note: A ready-to-download release package will be provided once the first binary release is published.*

### Option 2: Build from source

Clone the repository:

```powershell
git clone https://github.com/Julius-Watzling/TapoBridge.git
```

Navigate to the project:

```powershell
cd TapoBridge
```

Build the project:

```powershell
dotnet build
```

Run TapoBridge:

```powershell
dotnet run --project TapoBridge.Console
```

---

## Camera Setup

### TP-Link Tapo cameras

For RTSP access, Tapo cameras require a separate local Camera Account.

This is **not** your normal TP-Link account.

To create one:

1. Open the Tapo mobile application.
2. Select your camera.
3. Open **Camera Settings**.
4. Navigate to **Advanced Settings**.
5. Open **Camera Account**.
6. Create a username and password.

Enter these credentials when TapoBridge asks for them.

### Network requirements

Your computer and camera should be connected to the same local network.

Camera discovery uses ONVIF WS-Discovery. Video streaming uses RTSP.

TapoBridge is designed around local network communication. An internet connection is not required for local camera discovery or RTSP streaming.

---

## Privacy

TapoBridge is designed to operate locally.

- No TP-Link cloud account is required for local RTSP streaming.
- Camera credentials are used to authenticate with the camera.
- Camera passwords should never be committed to GitHub.
- No cloud-based video processing is intended.

---

## Technology Stack

| Technology | Purpose |
|---|---|
| C# | Main programming language |
| .NET | Application framework |
| ONVIF | Camera discovery |
| RTSP | Video streaming |
| OpenCvSharp | Video processing and preview |

---

## Project Structure

```text
TapoBridge/
├── TapoBridge.Console/
│   ├── Program.cs
│   └── TapoBridge.Console.csproj
├── .gitignore
├── LICENSE
└── README.md
```

---

## Roadmap

### Version 0.1.0
- Initial CLI
- Camera discovery
- Camera selection
- RTSP connection testing
- Basic onboarding

### Future versions
- Improved camera management
- Configuration storage
- Automatic reconnection
- Virtual webcam support
- GUI

---

## Contributing

Contributions, suggestions and bug reports are welcome.

If you encounter a problem:

1. Check whether your camera supports ONVIF or RTSP.
2. Make sure your computer and camera are on the same network.
3. Verify your Camera Account credentials.
4. Open an issue with a description of the problem.

Please do not include passwords, private camera URLs or other sensitive information in issues.

---

## License

TapoBridge is licensed under the MIT License.

See [LICENSE](LICENSE) for details.

---

## Author

**Julius Watzling**

GitHub: [@Julius-Watzling](https://github.com/Julius-Watzling)

Repository: [TapoBridge](https://github.com/Julius-Watzling/TapoBridge)

---

*Made to make local camera integration with Windows easier.*
