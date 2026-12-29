# VPNPotz: launcher de login para Riot Client

Estado: aprobado el 2026-12-29.

## Intención
Iniciar sesión en Riot Client saliendo por otra ubicación, gratis, y jugar después con la conexión normal.
El motivo concreto del usuario para cambiar la ubicación del login no está confirmado.

## Objetivos
- Listar las ubicaciones que `windscribe-cli locations` devuelva para la cuenta del usuario.
- "Conectar y abrir Riot": conectar, comprobar que cambió la IP pública, mostrar país y ciudad, abrir Riot Client.
- "Ya entré": desconectar la VPN.
- Si falla la conexión o la comprobación de IP, no abrir Riot, desconectar y mostrar el error.
- Elegir la ciudad de salida, con buscador; avisar si la ciudad buscada no está disponible.
- Recordar la última ubicación, para no saltar entre ciudades.
- Usar el logo de TwoBotz en la ventana, el ejecutable y la cabecera (pedido por el usuario).

## Fuera de alcance
- Cambiar la región de una cuenta Riot, bajar el ping o tunelizar la partida.
- Red VPN propia, túnel por proceso, rotación de cuentas de Windscribe.
- Modificar Riot Client, tocar Vanguard o guardar credenciales.

## Restricciones
- Windows, C#/.NET. Costo cero.
- Windscribe instalado y con sesión iniciada por el usuario; plan gratuito limitado en datos y ubicaciones.
- La app no promete ciudades: Texas, California y Boston solo aparecen si la CLI las lista.

## Enfoques
- **Windscribe Free + CLI (elegido):** permite elegir ubicación y automatizar; depende de un tercero.
- Proton Free: datos ilimitados, pero no permite elegir ubicación.
- VPN Gate: nodos de voluntarios con logs, inestables; descartado para un login.
- VPS propios: control total, pero cuestan dinero por ubicación.

## Por verificar en el PC del usuario
- Ruta y formato de salida real de `windscribe-cli` en Windows.
- Ubicaciones disponibles en el plan gratuito.
- Si Riot mantiene la sesión cuando cambia la IP tras el login.

## A criterio de quien implemente
Servicio de geolocalización de IP, tiempos de espera y detección de la ruta de Riot Client.
