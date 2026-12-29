# VPNPotz

A Windows app that logs you in to Riot Client from the city you choose, then puts you back on your normal connection to play. It uses your free Windscribe account.

- One `.exe` of about 180 KB. Nothing else to install: it runs on .NET Framework 4.8, included in Windows 10 (1903 or later) and Windows 11.
- No background service, no polling and no timers while idle.

## Use

1. Install [Windscribe](https://windscribe.com/download) and sign in.
2. Quit Riot Client, including from the system tray.
3. Open `VPNPotz.exe`, choose a city and press **Connect and open Riot**.
4. Sign in to Riot and press **I'm logged in**. The VPN disconnects.

Riot opens only after the app sees your IP change. If anything fails, the app disconnects the VPN.

## Limits

- Cities and data allowance depend on your Windscribe plan.
- It does not change your Riot account region or improve ping.
- While the VPN is on, all traffic from the PC goes through it.
- Logging in from different cities can trigger Riot checks or locks. Stick to one.

## Privacy

It never reads or stores credentials. It asks `ipinfo.io` for your public IP, and saves the last city and program paths in `%LOCALAPPDATA%\VPNPotz\settings.txt`.

## Development

Needs the .NET 10 SDK, on Windows or Linux.

```sh
dotnet test --project tests/VPNPotz.Core.Tests
dotnet build src/VPNPotz.App -c Release -o publish
```

Independent project, not affiliated with Riot Games or Windscribe. Flags: see [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
