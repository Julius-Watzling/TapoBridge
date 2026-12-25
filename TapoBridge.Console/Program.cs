//imports
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using OnvifDiscovery;
using OpenCvSharp;

//start screen



Console.Clear();



Console.WriteLine(@"  _______                ____       _     _            ");
Thread.Sleep(500);
Console.WriteLine(@" |__   __|              |  _ \     (_)   | |           ");
Thread.Sleep(500);
Console.WriteLine(@"    | | __ _ _ __   ___ | |_) |_ __ _  __| | __ _  ___ ");
Thread.Sleep(500);
Console.WriteLine(@"    | |/ _` | '_ \ / _ \|  _ <| '__| |/ _` |/ _` |/ _ \");
Thread.Sleep(500);
Console.WriteLine(@"    | | (_| | |_) | (_) | |_) | |  | | (_| | (_| |  __/");
Thread.Sleep(500);
Console.WriteLine(@"    |_|\__,_| .__/ \___/|____/|_|  |_|\__,_|\__, |\___|");
Thread.Sleep(500);
Console.WriteLine("            | |                              __/ |     ");
Thread.Sleep(500);
Console.WriteLine("            |_|                             |___/      ");
Thread.Sleep(500);

Console.WriteLine("TapoBridge v 0.0.1");

Thread.Sleep(3000);

Console.WriteLine();

Console.WriteLine("Welcome to TapoBridge");
Console.WriteLine();

Console.WriteLine("Select an option:");
Console.WriteLine();
Console.WriteLine("[1] Start");
Console.WriteLine("[2] Onboarding");
Console.WriteLine("[3] Exit");

Console.WriteLine("");
Console.WriteLine("Use Onboarding if this is your first time using TapoBridge");
Console.WriteLine();

//input

Console.Write("> ");
string choice = Console.ReadLine() ?? "";



//switch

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
        break;
    default:
        Console.WriteLine("Invalid option selected");
        break;
}

//core

static async Task StartTapoBridge()

{
        Console.WriteLine("Starting TapoBridge...");
        Console.WriteLine();

        await StartCameraSetup();


}

static async Task StartOnboarding()
{
        Console.WriteLine("TapoBridge Onboarding");
        Console.WriteLine("=====================");
        Console.WriteLine();
        Console.WriteLine("Let's set up your camera.");
        Console.WriteLine();
        Console.WriteLine("How would you like to find your camera?");
        Console.WriteLine();
        Console.WriteLine("[1] Automatically scan my network");
        Console.WriteLine("[2] Enter camera IP address manually");
        Console.WriteLine();
        Console.Write("> ");
        string choice = Console.ReadLine() ?? "";
        switch (choice)
        {
            case "1":
                Console.Clear();
                Console.WriteLine("Scanning your network...");
                Console.WriteLine();

                await StartCameraSetup();
                break;

            case "2":
                Console.Clear();
                Console.WriteLine("Enter your camera IP address:");
                Console.WriteLine();

                Console.Write("> ");

                string cameraIP = Console.ReadLine() ?? "";

                if (IPAddress.TryParse(cameraIP, out _))
                {
                    Console.WriteLine();
                    Console.WriteLine($"Camera IP: {cameraIP}");
                    Console.WriteLine("IP address accepted.");
                }
                else
                {
                    Console.WriteLine();
                    Console.WriteLine("Invalid IP address.");
                }

                break;

            default:
                Console.WriteLine();
                Console.WriteLine("Invalid option.");
                break;
        }

        Console.WriteLine();
        Console.WriteLine("Press any key to return...");
        Console.ReadKey(true);
    }





static async Task StartCameraSetup()
{
    List<CameraDevice> cameras = await ScanForCameras();

    if (cameras.Count == 0)
    {
        Console.WriteLine("No cameras found.");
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

    CameraDevice selectedCamera = cameras[cameraNumber - 1];

    Console.Clear();

    Console.WriteLine("Selected camera:");
    Console.WriteLine($"{selectedCamera.Model} - {selectedCamera.Address}");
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
    Console.WriteLine("Create a username and password if you haven't already.");
    Console.WriteLine();
    Console.WriteLine("IMPORTANT: These are NOT your TP-Link account credentials.");
    Console.WriteLine();






    Console.Write("Camera username: ");
    string username = Console.ReadLine() ?? "";

    Console.Write("Camera password: ");
    string password = ReadPassword();

    Console.WriteLine();
    Console.WriteLine();
    Console.WriteLine("Connecting to camera...");

    await ConnectToCamera(selectedCamera, username, password);
}







static async Task<List<CameraDevice>> ScanForCameras()
{
    List<CameraDevice> cameras = new List<CameraDevice>();

    Console.WriteLine("Searching for cameras...");
    Console.WriteLine();

    try
    {
        var discovery = new Discovery();
        int cameraCount = 0;

        await foreach (var device in discovery.DiscoverAsync(timeout: 3))
        {
            string address = device.Address.ToString();

            if (!cameras.Exists(camera => camera.Address == address))
            {
                CameraDevice camera = new CameraDevice(
                    device.Mfr?.ToString() ?? "Unknown",
                    device.Model?.ToString() ?? "Unknown",
                    address
                );

                cameras.Add(camera);
                cameraCount++;
                Console.WriteLine($"[{cameraCount}] {device.Model}");
                Console.WriteLine($"    Manufacturer: {device.Mfr}");
                Console.WriteLine($"    IP Address: {device.Address}");
                Console.WriteLine();
            }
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







static async Task ConnectToCamera(
    CameraDevice camera,
    string username,
    string password)
{
    string rtspUrl = $"rtsp://{Uri.EscapeDataString(username)}:{Uri.EscapeDataString(password)}@{camera.Address}:554/stream1";

    try
    {
        using var capture = new VideoCapture(
            rtspUrl,
            VideoCaptureAPIs.FFMPEG
        );

        if (!capture.IsOpened())
        {
            Console.WriteLine("Could not connect to camera.");
            return;
        }

        Console.WriteLine("Camera connected successfully.");
        Console.WriteLine("Press ESC to disconnect.");

        using var frame = new Mat();

        while (true)
        {
            if (!capture.Read(frame) || frame.Empty())
            {
                Console.WriteLine("Lost connection to camera.");
                break;
            }

            Cv2.ImShow("TapoBridge Camera Preview", frame);

            if (Cv2.WaitKey(1) == 27)
            {
                break;
            }
        }

        Cv2.DestroyAllWindows();
    }
    catch (Exception ex)
    {
        Console.WriteLine("Connection failed.");
        Console.WriteLine(ex.Message);
    }

    await Task.CompletedTask;
}






static string ReadPassword()
{
    StringBuilder password = new StringBuilder();

    while (true)
    {
        ConsoleKeyInfo key = Console.ReadKey(true);

        if (key.Key == ConsoleKey.Enter)
        {
            break;
        }

        if (key.Key == ConsoleKey.Backspace)
        {
            if (password.Length > 0)
            {
                password.Length--;
            }
        }
        else if (!char.IsControl(key.KeyChar))
        {
            password.Append(key.KeyChar);
        }
    }

    return password.ToString();
}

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
