# VPNPotz

App de Windows para iniciar sesión en Riot Client desde la ciudad que elijas y después jugar con tu conexión normal. Usa tu cuenta gratuita de Windscribe.

## Uso

1. Instala [Windscribe](https://windscribe.com/download) e inicia sesión.
2. Cierra Riot Client, también en la bandeja del sistema.
3. Abre `VPNPotz.exe`, elige una ciudad y pulsa **Conectar y abrir Riot**.
4. Inicia sesión en Riot y pulsa **Ya entré**. La VPN se desconecta.

Riot solo se abre cuando la app confirma que tu IP cambió. Si algo falla, desconecta la VPN.

## Límites

- Las ciudades y los datos disponibles dependen de tu plan de Windscribe.
- No cambia la región de tu cuenta Riot ni mejora el ping.
- Mientras la VPN está activa, pasa por ella el tráfico de todo el PC.
- Entrar desde ciudades distintas puede activar verificaciones o bloqueos en Riot. Usa siempre la misma.

## Privacidad

No lee ni guarda credenciales. Consulta `ipinfo.io` para conocer tu IP pública, y guarda la última ciudad y las rutas de los programas en `%LOCALAPPDATA%\VPNPotz\settings.json`.

## Desarrollo

Requiere el SDK de .NET 10.

```sh
dotnet test
dotnet publish src/VPNPotz.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish
```

Proyecto independiente, sin relación con Riot Games ni Windscribe.
