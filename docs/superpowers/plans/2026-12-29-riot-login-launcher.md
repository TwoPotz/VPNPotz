# VPNPotz Login Launcher Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** App de Windows que conecta Windscribe Free, verifica la IP, abre Riot Client y desconecta la VPN tras el login.

**Architecture:** `VPNPotz.Core` contiene la lógica sin dependencias de Windows y se prueba en Linux. `VPNPotz.App` es una ventana WinForms fina sobre `LoginSession`. La VPN se controla solo mediante `windscribe-cli`.

**Tech Stack:** .NET 10, C#, Avalonia 12, xUnit v3.

**Cambios durante la implementación (prevalecen sobre las tareas de abajo):**
- Avalonia sustituye a WinForms y se admiten sus paquetes NuGet (MIT): mejor interfaz, y se puede revisar con capturas desde Linux. La app usa `net10.0`.
- El estado de la ventana vive en `MainViewModel` (Core), con tests.
- El logo se muestra en tres piezas que se encienden con cada paso confirmado.
- La lista es por ciudad y tiene buscador; si la ciudad no está, lo dice.
- Un fallo al desconectar antes de empezar se tolera, porque puede no haber VPN activa.
- `StartAsync` recibe un callback de progreso; `SettingsStore` guarda también las rutas elegidas.

**Spec:** `docs/superpowers/specs/2026-12-29-riot-login-launcher-design.md`

## Global Constraints

- Core y tests: `net10.0`. App: `net10.0-windows`, con `EnableWindowsTargeting=true`. Nullable activado.
- Sin paquetes NuGet en Core ni App. Costo cero.
- UI en español. No mostrar ciudades que la CLI no haya devuelto.
- No leer, guardar ni registrar credenciales de Riot o Windscribe. No modificar Riot Client ni Vanguard.
- Ejecutar procesos con `ProcessStartInfo.ArgumentList`, nunca concatenando una línea de comandos.

## Review Focus

- VPN ya conectada al empezar: desconectar antes de medir la IP original (Task 3).
- Riot Client ya abierto: avisar y no conectar, porque su sesión ya usa la IP normal (Task 3).
- La CLI se cuelga o el usuario cancela: matar el proceso y desconectar (Tasks 1 y 3).
- Se cierra la ventana con la VPN activa: desconectar antes de salir (Task 4).
- La ubicación guardada ya no existe en el plan gratuito: no seleccionar ninguna (Task 4).

---

### Task 1: Control de Windscribe

**Files:**
- Create: `VPNPotz.sln`, `.gitignore`, `src/VPNPotz.Core/VPNPotz.Core.csproj`, `tests/VPNPotz.Core.Tests/VPNPotz.Core.Tests.csproj`
- Create: `src/VPNPotz.Core/ProcessRunner.cs`, `src/VPNPotz.Core/LocationParser.cs`, `src/VPNPotz.Core/WindscribeClient.cs`
- Test: `tests/VPNPotz.Core.Tests/ProcessRunnerTests.cs`, `LocationParserTests.cs`, `WindscribeClientTests.cs`

**Interfaces (produces):**
- `record ProcessResult(int ExitCode, string StdOut, string StdErr, bool TimedOut)`
- `interface IProcessRunner { Task<ProcessResult> RunAsync(string file, IReadOnlyList<string> args, TimeSpan timeout, CancellationToken ct); }`, implementada por `ProcessRunner`
- `record VpnLocation(string DisplayName, string ConnectArgument)`
- `static IReadOnlyList<VpnLocation> LocationParser.Parse(string output)`
- `interface IVpnClient { Task<IReadOnlyList<VpnLocation>> ListLocationsAsync(CancellationToken ct); Task ConnectAsync(VpnLocation location, CancellationToken ct); Task DisconnectAsync(CancellationToken ct); }`
- `WindscribeClient(IProcessRunner runner, string exePath)`, que implementa `IVpnClient`
- `class VpnException(string message) : Exception(message)`

**Supuesto por confirmar:** cada ubicación ocupa una línea `Región - Ciudad - Apodo` y `connect` acepta el apodo. Si la salida real del usuario difiere, cambiar el fixture del test y el parser antes de seguir.

- [ ] **Step 1:** Crear solución, proyectos y `.gitignore` (`bin/`, `obj/`, `publish/`). `dotnet build` termina sin errores.
- [ ] **Step 2: Tests que fallan**

```csharp
// LocationParserTests: Parses_region_city_nickname
var r = LocationParser.Parse("US Central - Dallas - Ranch\r\n\r\nCanada East - Toronto - The 6\n");
Assert.Equal(2, r.Count);
Assert.Equal(new VpnLocation("US Central - Dallas - Ranch", "Ranch"), r[0]);
// Line_without_separator_uses_whole_line
Assert.Equal("Toronto", LocationParser.Parse("Toronto")[0].ConnectArgument);
// Empty_output_returns_empty
Assert.Empty(LocationParser.Parse(""));

// WindscribeClientTests (runner falso que registra args)
// Connect_passes_name_as_single_argument
Assert.Equal(new[] { "connect", "The 6" }, runner.LastArgs);
// Disconnect_calls_cli
Assert.Equal(new[] { "disconnect" }, runner.LastArgs);
// Nonzero_exit_throws / Timeout_throws / Empty_locations_throws
await Assert.ThrowsAsync<VpnException>(() => client.ConnectAsync(loc, default));

// ProcessRunnerTests: Timeout_kills_process (sleep 30, timeout 200 ms)
Assert.True(result.TimedOut);
```

- [ ] **Step 3:** `dotnet test`. Esperado: FAIL por tipos inexistentes.
- [ ] **Step 4:** Implementar las interfaces. Timeouts: `locations` 15 s, `connect` 45 s, `disconnect` 15 s. Al vencer el timeout o cancelar, `Kill(entireProcessTree: true)`. El mensaje de `VpnException` incluye stderr o, si está vacío, stdout.
- [ ] **Step 5:** `dotnet test`. Esperado: PASS.
- [ ] **Step 6:** Commit `feat: control Windscribe through its CLI`.

### Task 2: IP pública y localización de Riot Client

**Files:**
- Create: `src/VPNPotz.Core/IpInfoClient.cs`, `src/VPNPotz.Core/RiotClient.cs`
- Test: `tests/VPNPotz.Core.Tests/IpInfoClientTests.cs`, `RiotClientTests.cs`

**Interfaces (produces):**
- `record IpInfo(string Ip, string City, string Region, string Country)`
- `interface IIpInfoClient { Task<IpInfo> GetAsync(CancellationToken ct); }`, implementada por `IpInfoClient(HttpClient http)`
- `static string? RiotClientLocator.Find(string installsJson, Func<string, bool> fileExists)`
- `interface IRiotLauncher { bool IsRunning { get; } void Launch(); }`, implementada por `RiotLauncher(string exePath)`

- [ ] **Step 1: Tests que fallan**

```csharp
// Parses_ipinfo_response (HttpMessageHandler falso)
Assert.Equal(new IpInfo("203.0.113.5", "Dallas", "Texas", "US"), await client.GetAsync(default));
// Missing_ip_throws
await Assert.ThrowsAsync<InvalidDataException>(() => client.GetAsync(default));
// Prefers_rc_live_then_rc_default
Assert.Equal("C:/Riot Games/Riot Client/RiotClientServices.exe", RiotClientLocator.Find(json, _ => true));
// Returns_null_when_file_missing / Returns_null_on_invalid_json
Assert.Null(RiotClientLocator.Find(json, _ => false));
Assert.Null(RiotClientLocator.Find("{", _ => true));
```

- [ ] **Step 2:** `dotnet test`. Esperado: FAIL.
- [ ] **Step 3:** Implementar. IP: `https://ipinfo.io/json`, timeout 8 s, `PooledConnectionLifetime = TimeSpan.Zero` para no reutilizar una conexión previa a la VPN. Riot: claves `rc_live` y `rc_default`; `IsRunning` busca el proceso `RiotClientServices`; `Launch` no añade argumentos.
- [ ] **Step 4:** `dotnet test`. Esperado: PASS.
- [ ] **Step 5:** Commit `feat: add IP check and Riot Client locator`.

### Task 3: Flujo de login

**Files:**
- Create: `src/VPNPotz.Core/LoginSession.cs`
- Test: `tests/VPNPotz.Core.Tests/LoginSessionTests.cs`

**Interfaces:**
- Consumes: `IVpnClient`, `IIpInfoClient`, `IRiotLauncher`
- Produces: `LoginSession(IVpnClient vpn, IIpInfoClient ip, IRiotLauncher riot, TimeSpan ipRetryDelay)`; `Task<IpInfo> StartAsync(VpnLocation location, CancellationToken ct)`; `Task FinishAsync()`; `bool IsActive`; `class LoginException(string message) : Exception(message)`

- [ ] **Step 1: Tests que fallan** (falsos que anotan llamadas en `log`)

```csharp
// Start_runs_in_safe_order
Assert.Equal(new[] { "disconnect", "ip", "connect", "ip", "launch" }, log);
// Same_ip_never_launches_and_disconnects
await Assert.ThrowsAsync<LoginException>(() => session.StartAsync(loc, default));
Assert.DoesNotContain("launch", log); Assert.Equal("disconnect", log.Last());
// Connect_failure_disconnects / Ip_failure_disconnects / Launch_failure_disconnects / Cancel_disconnects
Assert.Equal("disconnect", log.Last()); Assert.False(session.IsActive);
// Riot_already_running_stops_before_touching_vpn
Assert.Empty(log);
// Finish_disconnects_and_clears_active
Assert.False(session.IsActive);
// Finish_failure_keeps_active (para poder reintentar)
Assert.True(session.IsActive);
```

- [ ] **Step 2:** `dotnet test`. Esperado: FAIL.
- [ ] **Step 3:** Implementar. Tras conectar, consultar la IP hasta 5 veces separadas por `ipRetryDelay` (2 s en la app); se acepta cuando difiere de la original. La limpieza usa `CancellationToken.None` y no oculta el error original.
- [ ] **Step 4:** `dotnet test`. Esperado: PASS.
- [ ] **Step 5:** Commit `feat: add verified login flow`.

### Task 4: Ventana, logo y ubicación recordada

**Files:**
- Create: `src/VPNPotz.Core/SettingsStore.cs`, `src/VPNPotz.App/VPNPotz.App.csproj`, `src/VPNPotz.App/Program.cs`, `src/VPNPotz.App/MainForm.cs`
- Create: `src/VPNPotz.App/Assets/logo.png` (copia de `ui/icon.png` de TwoBotz), `src/VPNPotz.App/Assets/icon.ico` (copia de `rust/twobotz-desktop/icons/icon.ico`)
- Test: `tests/VPNPotz.Core.Tests/SettingsStoreTests.cs`

**Interfaces:**
- Consumes: `LoginSession`, `WindscribeClient`, `RiotClientLocator`
- Produces: `SettingsStore(string path)`; `string? LoadLastLocation()`; `void SaveLastLocation(string displayName)`; `static VpnLocation? SettingsStore.Match(string? saved, IReadOnlyList<VpnLocation> available)`

- [ ] **Step 1: Tests que fallan**

```csharp
// Round_trips_location
Assert.Equal("US Central - Dallas - Ranch", store.LoadLastLocation());
// Corrupt_or_missing_file_returns_null
Assert.Null(store.LoadLastLocation());
// Unavailable_saved_location_returns_null
Assert.Null(SettingsStore.Match("X - Y - Z", available));
```

- [ ] **Step 2:** `dotnet test` (FAIL), implementar en `%LOCALAPPDATA%\VPNPotz\settings.json`, `dotnet test` (PASS).
- [ ] **Step 3:** Construir la ventana. Logo sin deformar arriba (`PictureBoxSizeMode.Zoom`), `icon.ico` como icono del ejecutable y la ventana, lista de ubicaciones, estado y estos botones:
  - `Conectar y abrir Riot`: activo solo con una ubicación elegida y sin sesión activa.
  - `Cancelar`: activo solo mientras conecta.
  - `Ya entré`: activo solo con sesión activa.
  - `Actualizar`: vuelve a pedir las ubicaciones.
- [ ] **Step 4:** Rutas: CLI en `C:\Program Files\Windscribe\windscribe-cli.exe` y Riot en `C:\ProgramData\Riot Games\RiotClientInstalls.json`. Si falta alguna, permitir elegir el `.exe` con `OpenFileDialog`.
- [ ] **Step 5:** En `FormClosing` con conexión en curso o sesión activa: cancelar el cierre, desconectar y cerrar después. Si falla, mostrar el error y mantener la ventana abierta.
- [ ] **Step 6:** `dotnet build`. Esperado: 0 errores.
- [ ] **Step 7:** Commit `feat: add Windows launcher window with TwoBotz logo`.

### Task 5: Ejecutable y prueba en Windows

**Files:**
- Modify: `README.md`

- [ ] **Step 1:** `dotnet publish src/VPNPotz.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish`. Esperado: existe `publish/VPNPotz.exe` (`AssemblyName` = `VPNPotz`).
- [ ] **Step 2:** README con requisitos, uso, límites del plan gratuito y aviso de que no cambia la región de la cuenta.
- [ ] **Step 3:** Commit `docs: add usage and limits`.
- [ ] **Step 4: Prueba manual del usuario en su PC.** No marcar como hecha sin su confirmación:
  1. La lista coincide con `windscribe-cli locations`.
  2. Conectar muestra una IP nueva y después abre Riot.
  3. Tras `Ya entré`, vuelve la IP normal. Anotar si Riot mantiene la sesión.
  4. Cerrar la app con la VPN activa la desconecta.
