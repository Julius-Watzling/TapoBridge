#region imports

using System.Net;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OnvifDiscovery;
using OpenCvSharp;
using SharpOnvifClient.DeviceMgmt;
using SharpOnvifClient.Media;
using SharpOnvifClient.PTZ;
using SharpOnvifCommon.Onvif;

#endregion

#region Main Menu
Console.Clear();


Console.WriteLine(@"  _______                ____       _     _            ");
Thread.Sleep(10);
Console.WriteLine(@" |__   __|              |  _ \     (_)   | |           ");
Thread.Sleep(10);
Console.WriteLine(@"    | | __ _ _ __   ___ | |_) |_ __ _  __| | __ _  ___ ");
Thread.Sleep(10);
Console.WriteLine(@"    | |/ _` | '_ \ / _ \|  _ <| '__| |/ _` |/ _` |/ _ \");
Thread.Sleep(10);
Console.WriteLine(@"    | | (_| | |_) | (_) | |_) | |  | | (_| | (_| |  __/");
Thread.Sleep(10);
Console.WriteLine(@"    |_|\__,_| .__/ \___/|____/|_|  |_|\__,_|\__, |\___|");
Thread.Sleep(10);
Console.WriteLine("            | |                              __/ |     ");
Thread.Sleep(10);
Console.WriteLine("            |_|                             |___/      ");
Thread.Sleep(50);

Console.WriteLine($"TapoBridge v {typeof(CameraDevice).Assembly.GetName().Version?.ToString(3)}");


await ShowMainMenu();

#endregion

#region Menu Navigation

static async Task ShowMainMenu()
{
    while (true)
    {
        Console.Clear();
        Console.WriteLine();
        Console.WriteLine("Welcome to TapoBridge!");
        Console.WriteLine();
        Console.WriteLine("Select an Option:");
        Console.WriteLine();
        Console.WriteLine("[1] Start");
        Console.WriteLine("[2] Onboarding");
        Console.WriteLine("[3] Exit");
        Console.WriteLine();
        Console.WriteLine("If this is your first time using TapoBridge, onboarding is preferred.");
        Console.WriteLine();

        Console.Write("> ");
        string choice = Console.ReadLine() ?? "";

        switch (choice)
        {
            case "1":
                Console.Clear();
                await StartTapoBridge();
                break;

            case "2":
                Console.Clear();
                await StartOnboarding();
                break;

            case "3":
                Console.WriteLine("Goodbye!");
                return;

            default:
                Console.WriteLine("Invalid choice. Please select a valid option.");
                break;
        }
    }
}

#endregion

#region Application Startup

static async Task StartTapoBridge()
{
    Console.WriteLine("Starting TapoBridge...");
    Console.WriteLine();

    List<CameraConfiguration> cameras = LoadCameraConfigurations();

    if (cameras.Count == 0)
    {
        Console.WriteLine("No cameras found.");
        Console.WriteLine();
        await StartCameraSetup();
        return;
    }
    Console.WriteLine("Saved Cameras:");
    Console.WriteLine();

    for (int i = 0; i < cameras.Count; i++)
    {
        Console.WriteLine($"[{i + 1}] {cameras[i].Model} - {cameras[i].Address}");
    }

    Console.WriteLine();
    Console.WriteLine("[N] Add a new Camera");
    Console.WriteLine();
    Console.Write("> ");


    string choice = Console.ReadLine() ?? "";

    if (choice.Equals("N", StringComparison.OrdinalIgnoreCase))
    {
        await StartCameraSetup();
        return;
    }

    if (!int.TryParse(choice, out int cameraNumber) ||
        cameraNumber < 1 ||
        cameraNumber > cameras.Count)

    {
        Console.WriteLine("Invalid choice. Please select a valid camera number.");
        return;
    }

    CameraConfiguration selectedCamera = cameras[cameraNumber - 1];

    try


    {
        string password = DecryptPassword(selectedCamera.EncryptedPassword);

        CameraDevice camera = new CameraDevice(
            selectedCamera.Manufacturer,
            selectedCamera.Model,
            selectedCamera.Address
        );

        await ConnectToCamera(camera, selectedCamera.Username, password);
    }

    catch (Exception ex)
    {
        Console.WriteLine("Could not load saved camera credentials.");
        Console.WriteLine(ex.Message);
    }

}

#endregion

#region Onboarding

static async Task StartOnboarding()

{
    Console.WriteLine("TapoBridge Onboarding");
    Console.WriteLine("=====================");
    Console.WriteLine();
    Console.WriteLine("Lets set up your camera.");
    Console.WriteLine();
    Console.WriteLine("How would you like to find your camera?");
    Console.WriteLine();
    Console.WriteLine("[1] Automatically scan my network for camera");
    Console.WriteLine("[2] Enter camera IP adress manuelly");
    Console.WriteLine();

    Console.Write("> ");
    string choice = Console.ReadLine() ?? "";

    switch (choice)
    {
        case "1":
            Console.Clear();
            await StartCameraSetup();
            break;

        case "2":
            Console.Clear();
            Console.WriteLine("Enter your camera IP address:");
            Console.Write("> ");
            string cameraIP = Console.ReadLine() ?? "";
            if (IPAddress.TryParse(cameraIP, out _))
            {
                CameraDevice camera = new CameraDevice("Unknown", "Unknown", cameraIP);
                await ConfigureCamera(camera);
            }
            else
            {
                Console.WriteLine("Invalid IP address.");
            }

            break;



        default:
            Console.WriteLine("Invalid choice. Please select a valid option.");
            break;

    }
}

#endregion

#region Camera Management

static async Task StartCameraSetup()
{
    List<CameraDevice> cameras = await ScanForCameras();

    if (cameras.Count == 0)
    {
        Console.WriteLine("No cameras found on the network.");
        Console.ReadKey(true);
        return;
    }
    Console.WriteLine();
    Console.WriteLine("Select your camera:");
    Console.WriteLine();

    for (int i = 0; i < cameras.Count; i++)
    {
        Console.WriteLine($"[{i + 1}] {cameras[i].Model} - {cameras[i].Address}");
    }
    Console.WriteLine();
    Console.Write("> ");

    string choice = Console.ReadLine() ?? "";

    if (!int.TryParse(choice, out int cameraNumber) ||
        cameraNumber < 1 ||
        cameraNumber > cameras.Count)
    {
        Console.WriteLine("Invalid selection.");
        Console.ReadKey(true);
        return;
    }

    Console.Clear();

    await ConfigureCamera(cameras[cameraNumber - 1]);

}

static async Task ConfigureCamera(CameraDevice camera)
{
    Console.WriteLine("Selected camera:");
    Console.WriteLine($"{camera.Model} - {camera.Address}");
    Console.WriteLine();

    Console.WriteLine("Camera Account credentials");
    Console.WriteLine("---------------------------");
    Console.WriteLine();
    Console.WriteLine("You can find or create these credentials in the Tapo app:");
    Console.WriteLine();
    Console.WriteLine("1. Open the Tapo app.");
    Console.WriteLine("2. Select your camera.");
    Console.WriteLine("3. Open Camera Settings.");
    Console.WriteLine("4. Go to Advanced Settings.");
    Console.WriteLine("5. Open Camera Account.");
    Console.WriteLine();
    Console.WriteLine("IMPORTANT: These are NOT your TP-Link account credentials.");
    Console.WriteLine();

    Console.Write("Camera username: ");
    string username = Console.ReadLine() ?? "";

    Console.Write("Camera password: ");
    string password = ReadPassword();

    Console.WriteLine();

    SaveCameraConfiguration(camera, username, password);

    await ConnectToCamera(camera, username, password);
}

#endregion

#region Camera Discovery

static async Task<List<CameraDevice>> ScanForCameras()
{
    List<CameraDevice> cameras = new List<CameraDevice>();

    Console.WriteLine("Searching for cameras...");
    Console.WriteLine();

    try
    {
        var discovery = new Discovery();

        await foreach (var device in discovery.DiscoverAsync(timeout: 1))
        {
            string address = device.Address.ToString();

            if (cameras.Exists(camera => camera.Address == address))
                continue;

            CameraDevice camera = new CameraDevice(
                device.Mfr?.ToString() ?? "Unknown",
                device.Model?.ToString() ?? "Unknown",
                address
            );

            cameras.Add(camera);

            Console.WriteLine($"[{cameras.Count}] {camera.Model}");
            Console.WriteLine($"    Manufacturer: {camera.Manufacturer}");
            Console.WriteLine($"    IP Address: {camera.Address}");
            Console.WriteLine();
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine("Camera discovery failed.");
        Console.WriteLine(ex.Message);
    }

    Console.WriteLine($"Found {cameras.Count} compatible device(s).");

    return cameras;
}

#endregion

#region Camera Connection & Reconnection

static async Task ConnectToCamera(
    CameraDevice camera,
    string username,
    string password)
{
    const int maxAttempts = 5;
    const int reconnectDelay = 1000;

    string rtspUrl =
        $"rtsp://{Uri.EscapeDataString(username)}:{Uri.EscapeDataString(password)}@{camera.Address}:554/stream1";

    bool connected = false;
    int attempt = 0;

    while (true)
    {
        attempt++;

        try
        {
            Console.WriteLine($"Connecting to camera... (attempt {attempt})");

            using var capture = new VideoCapture(
                rtspUrl,
                VideoCaptureAPIs.FFMPEG,
                [53, 5000, 54, 2000]
            );

            bool isOpened = capture.IsOpened();
            if (isOpened)
                capture.Set(VideoCaptureProperties.BufferSize, 1);

            if (!isOpened)
            {
                if (!connected && attempt >= maxAttempts)
                {
                    Console.WriteLine("Could not connect to camera. Check the credentials and network connection.");
                    return;
                }
            }
            else
            {
                connected = true;
                Console.WriteLine("Camera connected successfully.");

                CameraPtzController? ptzController = null;
                string ptzStatus = "PTZ unavailable - see console";
                try
                {
                    ptzController = await CreateCameraPtzController(camera, username, password);
                    if (ptzController is not null)
                        ptzStatus = "PTZ ready";
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Could not initialize camera pan/tilt controls.");
                    Console.WriteLine(ex.Message);
                    ptzStatus = "PTZ setup failed - see console";
                }

                bool reconnect;
                Func<float, float, Task>? moveCamera = ptzController is null
                    ? null
                    : ptzController.MoveAsync;
                Func<Task>? stopCamera = ptzController is null
                    ? null
                    : ptzController.StopAsync;

                using (ptzController)
                {
                    Console.WriteLine("Press ESC or close the preview window to disconnect.");
                    if (ptzController is not null)
                        Console.WriteLine("Use the arrow keys to move the camera.");

                    reconnect = TapoBridge.CameraPreview.Show(
                        capture,
                        moveCamera,
                        stopCamera,
                        ptzStatus
                    );
                }

                if (!reconnect)
                {
                    Console.WriteLine("Camera disconnected.");
                    return;
                }

                Console.WriteLine("Lost connection to camera.");
            }
        }
        catch (Exception ex)
        {
            if (!connected && attempt >= maxAttempts)
            {
                Console.WriteLine("Connection failed. Check the credentials and network connection.");
                Console.WriteLine(ex.Message.Replace(rtspUrl, "[redacted]"));
                return;
            }
        }

        Console.WriteLine($"Reconnecting in {reconnectDelay / 1000} seconds...");
        await Task.Delay(reconnectDelay);
    }
}

#endregion

#region Camera PTZ Control

static async Task<CameraPtzController?> CreateCameraPtzController(
    CameraDevice camera,
    string username,
    string password)
{
    string[] deviceAddresses =
    [
        $"http://{camera.Address}:2020/onvif/device_service",
        $"http://{camera.Address}/onvif/device_service"
    ];
    Exception? lastError = null;

    foreach (string deviceAddress in deviceAddresses)
    {
        try
        {
            using var deviceClient = new DeviceClient(deviceAddress, username, password);
            var services = await deviceClient.GetServicesAsync(false);

            var ptzService = services.Service.FirstOrDefault(
                service => service.Namespace.EndsWith("/ptz/wsdl", StringComparison.OrdinalIgnoreCase)
            );
            var mediaService = services.Service.FirstOrDefault(
                service => service.Namespace.EndsWith("/media/wsdl", StringComparison.OrdinalIgnoreCase)
            );

            if (ptzService is null || mediaService is null)
                continue;

            using var mediaClient = new MediaClient(mediaService.XAddr, username, password);
            var profiles = await mediaClient.GetProfilesAsync();
            var profile = profiles.Profiles.FirstOrDefault(
                cameraProfile => cameraProfile.PTZConfiguration is not null
            ) ?? profiles.Profiles.FirstOrDefault();

            if (profile is not null)
                return new CameraPtzController(ptzService.XAddr, username, password, profile.token);
        }
        catch (Exception ex)
        {
            lastError = ex;
        }
    }

    if (lastError is not null)
        throw new InvalidOperationException("Could not find an ONVIF PTZ profile on ports 2020 or 80.", lastError);

    Console.WriteLine("No ONVIF PTZ service or media profile was found on ports 2020 or 80.");
    return null;
}

#endregion

#region Configuration Storage

static string GetConfigurationPath()
{
    string folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "TapoBridge"
    );

    Directory.CreateDirectory(folder);

    return Path.Combine(folder, "cameras.json");
}

static List<CameraConfiguration> LoadCameraConfigurations()
{
    string path = GetConfigurationPath();

    if (!File.Exists(path))
        return new List<CameraConfiguration>();

    try
    {
        string json = File.ReadAllText(path);

        return JsonSerializer.Deserialize<List<CameraConfiguration>>(json)
            ?? new List<CameraConfiguration>();
    }
    catch
    {
        Console.WriteLine("Could not load camera configurations.");
        return new List<CameraConfiguration>();
    }
}

static void SaveCameraConfiguration(
    CameraDevice camera,
    string username,
    string password)
{
    try
    {
        List<CameraConfiguration> cameras = LoadCameraConfigurations();

        string encryptedPassword = Convert.ToBase64String(
            ProtectedData.Protect(
                Encoding.UTF8.GetBytes(password),
                null,
                DataProtectionScope.CurrentUser
            )
        );

        CameraConfiguration configuration = new CameraConfiguration
        {
            Manufacturer = camera.Manufacturer,
            Model = camera.Model,
            Address = camera.Address,
            Username = username,
            EncryptedPassword = encryptedPassword
        };

        int existingCamera = cameras.FindIndex(
            saved => saved.Address == camera.Address
        );

        if (existingCamera >= 0)
            cameras[existingCamera] = configuration;
        else
            cameras.Add(configuration);

        string json = JsonSerializer.Serialize(
            cameras,
            new JsonSerializerOptions { WriteIndented = true }
        );

        File.WriteAllText(GetConfigurationPath(), json);

        Console.WriteLine("Camera configuration saved.");
    }
    catch (Exception ex)
    {
        Console.WriteLine("Could not save camera configuration.");
        Console.WriteLine(ex.Message);
    }
}

#endregion

#region Password Security

static string DecryptPassword(string encryptedPassword)
{
    byte[] encryptedData = Convert.FromBase64String(encryptedPassword);

    byte[] password = ProtectedData.Unprotect(
        encryptedData,
        null,
        DataProtectionScope.CurrentUser
    );

    return Encoding.UTF8.GetString(password);
}

static string ReadPassword()
{
    StringBuilder password = new StringBuilder();

    while (true)
    {
        ConsoleKeyInfo key = Console.ReadKey(true);

        if (key.Key == ConsoleKey.Enter)
            break;

        if (key.Key == ConsoleKey.Backspace)
        {
            if (password.Length > 0)
            {
                password.Length--;
                Console.Write("\b \b");
            }
        }
        else if (!char.IsControl(key.KeyChar))
        {
            password.Append(key.KeyChar);
            Console.Write("*");
        }
    }

    Console.WriteLine();

    return password.ToString();
}

#endregion

#region Data Models

sealed class CameraDevice
{
    public CameraDevice(string manufacturer, string model, string address)
    {
        Manufacturer = manufacturer;
        Model = model;
        Address = address;
    }

    public string Manufacturer { get; }
    public string Model { get; }
    public string Address { get; }
}

sealed class CameraConfiguration
{
    public string Manufacturer { get; set; } = "";
    public string Model { get; set; } = "";
    public string Address { get; set; } = "";
    public string Username { get; set; } = "";
    public string EncryptedPassword { get; set; } = "";
}

#endregion

#region Camera PTZ Controller

sealed class CameraPtzController : IDisposable
{
    private readonly PTZClient client;
    private readonly string profileToken;
    private bool commandFailed;

    public CameraPtzController(string address, string username, string password, string profileToken)
    {
        client = new PTZClient(address, username, password);
        this.profileToken = profileToken;
    }

    public async Task MoveAsync(float pan, float tilt)
    {
        if (commandFailed)
            return;

        try
        {
            await client.ContinuousMoveAsync(
                profileToken,
                new PTZSpeed { PanTilt = new Vector2D { x = pan, y = tilt } },
                "PT1S"
            );
        }
        catch (Exception ex)
        {
            commandFailed = true;
            Console.WriteLine("Camera pan/tilt command failed.");
            Console.WriteLine(ex.Message);
        }
    }

    public async Task StopAsync()
    {
        if (commandFailed)
            return;

        try
        {
            await client.StopAsync(profileToken, true, true);
        }
        catch (Exception ex)
        {
            commandFailed = true;
            Console.WriteLine("Could not stop camera movement.");
            Console.WriteLine(ex.Message);
        }
    }

    public void Dispose()
    {
        client.Dispose();
    }
}

#endregion
