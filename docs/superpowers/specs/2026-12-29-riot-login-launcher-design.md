# VPNPotz: Riot login launcher

Approved 2026-12-29, then extended by the user: English everywhere, as light as possible, near-zero CPU, city picker, country flags.

## Goal
Sign in to Riot Client from another city for free, then play on the normal connection.

## Behaviour
- List the cities `windscribe-cli locations` returns, with search and country flags. Say so when a searched city is not listed.
- Connect, confirm that the public IP changed, show it, and only then open Riot Client.
- "I'm logged in" disconnects the VPN.
- On any failure, cancel or window close: disconnect and do not open Riot.
- If disconnecting fails, say that the VPN may still be on, and offer retry or "It's already off".
- Import WireGuard files as extra locations. Refuse files with commands, store them encrypted, and allow removing them.
- Search by city, US state or country.
- If a WireGuard tunnel was left on, ask to disconnect it at startup.
- Remember the last city.
- Use the TwoBotz logo. Its three pieces show the progress of the connection.

## Out of scope
Changing the Riot account region, lowering ping, tunnelling matches, an own VPN network, per-process tunnels, rotating Windscribe accounts, modifying Riot Client or Vanguard, storing credentials.

## Technology
- WinForms on .NET Framework 4.8 with custom-drawn controls: ships with Windows, so the app is one small file. An Avalonia version was built first and dropped: 50 MB.
- `VPNPotz.Core` holds the logic and is tested on .NET 10. The app compiles the same source files.

## To verify on Windows
- The real path and output format of `windscribe-cli`, assumed to be `Region - City - Nickname`.
- Which cities the free plan includes.
- Whether Riot keeps the session when the IP changes after login.
- Known limit: if another VPN is on and cannot be turned off, the "original" IP is that VPN's. The app stops if Windscribe does not answer, but cannot detect every case.
