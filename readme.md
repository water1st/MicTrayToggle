# MicTrayToggle

MicTrayToggle is a small Windows system tray utility for toggling the mute state of the default microphone.

It is built with C#, .NET 8, and WinForms. The app does not show a main window; it only runs from the notification area.

## Features

- Runs as a tray-only WinForms application.
- Left-click the tray icon to mute or unmute the microphone.
- Right-click the tray icon to open a menu with:
  - Toggle microphone action.
  - Exit.
- Updates the tray tooltip after each state change.
- Shows a short balloon notification after a successful toggle.
- Uses a single-instance guard so launching the app again does not create another tray icon.
- Uses Windows Core Audio COM APIs directly.
- Does not require administrator privileges.
- Does not disable audio devices, uninstall drivers, or change Windows privacy permissions.

## How It Works

MicTrayToggle reads and writes the mute state through `IAudioEndpointVolume`.

When toggling, it tries the default capture endpoint for these Windows audio roles:

- `eConsole`
- `eMultimedia`
- `eCommunications`

The app de-duplicates endpoints by device ID before applying the mute state. This helps when the default device and default communication device are different, while avoiding repeated calls for the same endpoint.

## Requirements

- Windows 10 or later.
- .NET 8 SDK for building from source.

## Build

From the repository root:

```powershell
dotnet build
```

## Run

From the repository root:

```powershell
dotnet run --project .\MicTrayToggle.csproj
```

After startup, look for the tray icon in the Windows notification area. No main window is shown.

## Publish a Single-File EXE

Use this command to publish a self-contained `win-x64` build:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o artifacts\publish\win-x64-single
```

The published executable will be:

```text
artifacts\publish\win-x64-single\MicTrayToggle.exe
```

## Start on Login

To start MicTrayToggle when Windows starts:

1. Publish the app using the command above.
2. Create a shortcut to:

   ```text
   artifacts\publish\win-x64-single\MicTrayToggle.exe
   ```

3. Open the Windows startup folder:

   ```text
   shell:startup
   ```

4. Put the shortcut in that folder.

## Troubleshooting

### The app starts but does not show a window

This is expected. MicTrayToggle is a tray-only application.

### Starting the app again appears to do nothing

This is expected when an instance is already running. The app uses a named mutex to prevent duplicate tray icons.

### Toggling fails

MicTrayToggle shows a message box with the failure reason when it cannot read or update the microphone endpoint. Common causes include:

- No default recording device is configured.
- The default recording device is unavailable.
- Windows Core Audio returns a COM error for the selected endpoint.

The tray process should keep running after the error.

## Project Structure

- `Program.cs` - application entry point and single-instance guard.
- `MicTrayApplicationContext.cs` - tray icon lifecycle, context menu, notifications, and exit handling.
- `CoreAudioMicrophoneController.cs` - Windows Core Audio COM interop and microphone mute control.
- `TrayIconFactory.cs` - generated tray icon drawing.
- `MicrophoneStatus.cs` - microphone status enum.
- `MicTrayToggle.csproj` - .NET project configuration.
