<div align="center">

<img src="docs/images/2-connect.png" alt="VPNPotz connecting to Dallas: the logo lights up piece by piece as each step is confirmed" width="820">

# VPNPotz

**Log in to Riot Client from the city you choose, then play on your own connection.**

<a href="download/VPNPotz.exe?raw=true"><img src="docs/images/download.svg" alt="Download VPNPotz.exe for Windows" width="300"></a>

![Windows 10 and 11](https://img.shields.io/badge/Windows-10%20%7C%2011-007ACC)
![C#](https://img.shields.io/badge/C%23-.NET%20Framework%204.8-FFC341)
![113 tests](https://img.shields.io/badge/tests-113-FF4654)
![209 KB](https://img.shields.io/badge/size-209%20KB-2E9BE6)

</div>

A VPN is useful for a login, but it gets in the way of a match: all your traffic takes the longer route. VPNPotz uses one only for the seconds the login takes. It connects through your free [Windscribe](https://windscribe.com) account or a WireGuard file from another provider, checks that your public IP really changed, opens Riot Client, and disconnects when you are in.

> **Status: v0.1, not yet tested with real Windscribe and Riot accounts.** Every push opens the app on a real Windows machine, with a stand-in for Windscribe, and checks that it responds. See [what is left to verify](#status).

## Highlights

- **Fails safe.** Riot Client never opens until a new public IP has been seen. Any error, cancel or window close disconnects the VPN.
- **One 209 KB file.** No installer or runtime to download, since .NET Framework 4.8 comes with Windows.
- **Almost no CPU.** No service, polling or idle timers: about 0.25% of one core at rest, measured on Linux with Mono.
- **Search by city, state or country.** Ignores case and accents, shows flags for 96 countries and the state of US cities.
- **Bring your own locations.** Import WireGuard `.conf` files to add cities that your Windscribe plan lacks.
- **Careful with secrets.** It never reads or stores a Riot or Windscribe password, and encrypts imported WireGuard keys.

## How it looks

| 1. Choose a city | 2. Sign in |
|---|---|
| ![City list with flags, Dallas selected](docs/images/1-choose.png) | ![VPN confirmed and Riot open](docs/images/3-sign-in.png) |

The logo is the progress bar. Yellow is your connection, blue is the VPN exit and red is Riot Client. Each piece lights up only when its step is confirmed. *Screenshots use sample cities and IPs.*

## How it works

```mermaid
flowchart TD
    A[Choose a city] --> B{Riot Client closed?}
    B -- no --> X[Explain and stop]
    B -- yes --> C[Turn off Windscribe and read the real IP]
    C --> D[Connect to the city]
    D --> E{Public IP changed?}
    E -- "no, after 5 checks" --> Y[Disconnect and explain]
    E -- yes --> F[Open Riot Client]
    F --> G["You sign in and press I'm logged in"]
    G --> H[Disconnect and play]
```

## Engineering notes

**From 50 MB to 209 KB.** The first version used Avalonia and shipped its own .NET runtime and graphics engine. It looked right but weighed 50 MB, too much for a tool that runs for a minute. I rebuilt it on WinForms with custom-drawn buttons, list and logo, and replaced modern-only APIs with ones Windows already includes.

**The view knows nothing.** `MainViewModel` decides every state and message, and the window only draws it. That lets the whole flow be tested without opening a window or a VPN, including races such as closing the app halfway through a disconnect.

**Do not trust an exit code.** The command-line tool reporting success does not prove that traffic is using the VPN. The app compares the public IP before and after, and opens a new connection for each check, because a reused one could still report the old address.

**A stuck VPN is its own state.** If disconnecting fails, the app does not pretend it worked. It warns that the VPN may still be on, and offers a retry or a way out after checking Windscribe by hand.

**Imported files are not trusted.** A WireGuard file can carry a private key and commands to run. The app refuses files with commands, rebuilds the rest from a short list of known fields, and never prints a key in an error. Files are stored encrypted with Windows DPAPI. The readable copy that WireGuard needs exists only while connected.

**Surviving a crash.** A WireGuard tunnel is a Windows service, so it can outlive the app. At startup the app looks for its own tunnel and asks you to disconnect it before anything else.

**Mono is not Windows.** The first build passed its tests and ran on Linux, then crashed on a real PC: measuring the screen DPI created the window before its controls existed. CI now opens the app on Windows, clicks its main button and checks that Riot stays closed when the IP does not change.

**Child processes are awkward.** A command-line tool can finish while a program it started keeps its output open, which looks like a hang. The runner waits for the process itself, gives the output one more second, and stops only the tool, never the Windscribe app.

### Structure

```text
src/VPNPotz.Core     Login flow, view model, Windscribe, WireGuard, IP check, Riot Client, settings
src/VPNPotz.App      WinForms window and custom-drawn controls
tests/               113 xUnit tests with fake VPN, IP and Riot
download/            Ready-to-run VPNPotz.exe
docs/                Design document and screenshots
```

The app compiles the Core source files directly instead of referencing a library, which keeps it to a single file. The same sources are tested on .NET 10.

## Get started

You need Windows 10 (1903 or later) or Windows 11, and a Windscribe account.

1. **[Download VPNPotz.exe](download/VPNPotz.exe?raw=true)**. There is nothing to install.
2. Install [Windscribe](https://windscribe.com/download) and sign in. Turn off any other VPN.
3. Quit Riot Client, including from the system tray.
4. Open `VPNPotz.exe`, choose a city and press **Connect and open Riot**.
5. Sign in to Riot and press **I'm logged in**.

The file is not code-signed, so Windows SmartScreen may warn you. You can check the file with `Get-FileHash VPNPotz.exe`, or build it yourself instead.

```text
SHA-256  5d5852bf68b97c4e4f4577a4b328fe08478fb763be33b7084e8d3bd96ee230ae
```

### Add more cities

1. Install [WireGuard](https://www.wireguard.com/install/).
2. Download a WireGuard `.conf` file from your VPN provider.
3. Press **Add WireGuard location** and choose it. The app finds its city and state.

Windows asks for administrator permission when you connect to and disconnect from these locations.

### Build from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```sh
git clone https://github.com/TwoPotz/VPNPotz.git
cd VPNPotz
dotnet build src/VPNPotz.App -c Release -o publish
```

Run the tests on Windows or Linux:

```sh
dotnet test --project tests/VPNPotz.Core.Tests
```

## Status

Still to verify on a real Windows PC:

- [ ] The format of the Windscribe city list, currently assumed to be `Region - City - Nickname`
- [ ] Which cities a free account can use
- [ ] Connecting and disconnecting an imported WireGuard location
- [ ] That Riot keeps the session after the VPN disconnects

## Limits

- It does not change the region of a Riot account or lower ping.
- While the VPN is on, all traffic from the PC goes through it.
- The city of an imported location comes from the server IP, so it is an estimate. The app shows the real exit once connected.
- If another VPN stays on, the app can mistake its IP for your real one.
- Logging in from different cities can trigger Riot security checks or locks. Stick to one, and follow Riot's terms.

## Privacy

The app sends no analytics. It asks [ipinfo.io](https://ipinfo.io) for your public IP during a login, and for the city of a server when you import a WireGuard file. In `%LOCALAPPDATA%\VPNPotz` it stores the last city, program paths and encrypted WireGuard files. **Remove location** deletes a file.

## License

[MIT](LICENSE)

---

Made by [TwoPotz](https://github.com/TwoPotz). Independent project, not affiliated with or endorsed by Riot Games or Windscribe. Flags from [flag-icons](https://github.com/lipis/flag-icons) (MIT), see [third-party notices](THIRD-PARTY-NOTICES.txt).
