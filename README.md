# Simulacro de Incendio FICCT – UAGRM (Módulo 236)

Segundo parcial: simulacro de incendio en primera persona en la Facultad de Ingeniería en Ciencias
de la Computación y Telecomunicaciones (FICCT), Módulo 236 de la Ciudad Universitaria (UAGRM),
hecho con **Unity 6000.4.9f1 (Unity 6.4)**, URP 17.4.0, Input System 1.19.0 y AI Navigation 2.0.16.

## Cómo abrir y generar la escena
1. Abrir la carpeta del proyecto con Unity Hub usando **Unity 6000.4.9f1**.
2. Menú **FICCT > Construir Escenario Completo**. El script `Assets/Editor/ConstruirEscenarioFICCT.cs`
   construye el edificio, hornea el NavMesh, guarda `Assets/Scenes/Escenario.unity` y lo agrega a Build Settings.
   - También por consola:
     `Unity.exe -batchmode -quit -projectPath . -executeMethod ConstruirEscenarioFICCT.ConstruirYGuardarBatch -logFile build.log`
3. Abrir `Assets/Scenes/Escenario.unity` y pulsar Play.

## Generar el ejecutable (Windows)
File > Build Profiles > Windows > comprobar que `Scenes/Escenario` está en la lista > **Build** (carpeta `Builds/`, ignorada por Git).

## Controles
| Tecla | Acción |
|---|---|
| W A S D | Moverse |
| Shift izquierdo | Correr |
| Ratón | Mirar |
| C / Ctrl izquierdo | Agacharse / levantarse (menos daño por humo) |
| E | Interactuar (rescatar, guiar, pulsador, puerta, verificar aula, recoger extintor) |
| Clic izquierdo / F | Usar el extintor (mantener) |
| R | Reiniciar al terminar |

## Misiones y condiciones
- La alarma suena sola a los 25 s (detector del Piso 3) o antes si usas el **pulsador** del Piso 1.
- **Obligatorio:** rescatar a las **3 personas atrapadas** (Piso 1 baño del fondo, Piso 2 Aula 236-27, Piso 3 Laboratorio de Cómputo 1): mírala, pulsa E y te seguirá hasta el patio.
- **Misiones extra (mínimo 1):** activar el pulsador de alarma, cerrar la puerta cortahumo del Laboratorio de Cómputo 1 (Piso 3) para que el humo no invada el pasillo, verificar que el Aula 236-12 (Piso 1) quedó vacía.
- **Opcional:** guiar a las 2 personas desorientadas (esfera amarilla), apagar fuegos pequeños con el extintor.
- **Éxito:** llegas al punto de encuentro (cancha al este) con los 3 rescatados y al menos 1 misión extra.
- **Fracaso:** mueres por fuego o humo, se acaba el tiempo (7 min) o llegas sin cumplir los objetivos.
- La pantalla final muestra el tiempo, las personas salvadas, las misiones y el resultado, con botón **Reiniciar**.

## Escenario (Módulo 236)
Bloque rectangular de 66 × 24 m con 4 niveles (Planta Baja, Piso 1, Piso 2 y Piso 3, de 3,3 m de altura cada uno), con **azotea plana de concreto y parapeto**
(no es techo de casa) y fachada blanca/gris claro con franjas horizontales de ventanas con marco de aluminio.
Por dentro tiene un **pasillo central cerrado**: paredes blancas, cielo raso blanco plano, zócalo gris oscuro, piso de cerámica claro, luminarias
fluorescentes de doble tubo, ventanas altas sobre las puertas, tuberías rojas contra incendio, puertas de madera café oscuro con vidrio angosto
(dobles en laboratorios y auditorio), placas azules con el número `236 / aula` sobre cada puerta y murales azules al lado.
Las escaleras norte y sur están encerradas entre muros blancos, son de terrazo gris con pasamanos metálicos, tienen dos tramos y llevan `NavMeshLink`.

| Piso | Distribución |
|---|---|
| Planta Baja | Baños (fondo sur), Aulas 236-01 y 236-02, Auditorio 236, Decanatura, Dirección de Carreras, Sala de Docentes, Vestíbulo y Hall Este |
| Piso 1 | Baños (fondo sur), Aulas 236-11 a 236-19 |
| Piso 2 | Baños (fondo sur), Aulas 236-21 a 236-29 |
| Piso 3 (último) | Baños (fondo sur) y **laboratorios con computadoras**: Cómputo 1, Cómputo 2, Cómputo 3, Redes y Telecom. y Robótica |

Los **baños están al fondo (extremo sur) de cada piso**, con azulejo blanco, piso oscuro, cubículos metálicos, mesón de granito con espejo y celosía.
Las aulas tienen pupitres, pizarra blanca, cortinas azul oscuro y aire acondicionado split; los laboratorios tienen filas de mesas con monitores,
teclados, CPU, sillas, pizarra blanca y rack de red. El incendio empieza en el Laboratorio de Cómputo 1 (Piso 3).
Hay 3 salidas: la principal al norte, la de emergencia al sur y la puerta este al patio.
El punto de encuentro es la cancha sintética del este (`ZonaSegura`).

## Trazabilidad de requerimientos
| Requerimiento del enunciado | Implementación |
|---|---|
| Ambiente FICCT con varios pisos, aulas, laboratorio, escaleras y patio | `Assets/Editor/ConstruirEscenarioFICCT.cs` (`Distribucion`, `ConstruirPiso`, `Fachada`, `DetallesPasillo`, `Banos`, `Escalera`, `Techo`, `PatioYZonaSegura`) → objetos `Modulo236_FICCT`, `Patio_Cancha_PuntoEncuentro` |
| ≥ 2 salidas (una de emergencia) | `Salida_Norte_Principal`, `Salida_Sur_Emergencia`, `Salida_Este_Patio` (builder) |
| Colisiones coherentes y límites | BoxColliders en muros, losas, rampas y `Limite_Mapa`; `Assets/Scripts/LimiteEscenario.cs` |
| ≥ 20 personas con NavMesh, actividad previa, velocidades y rutas variadas | `Assets/Scripts/Emergencia/PersonaEvacuando.cs` (24 NPC en `Personas`, patrulla, 3 salidas, velocidad de 3,2 a 5,2) + `NavMesh_Surface` |
| Persona desorientada que espera al jugador | `PersonaEvacuando.esDesorientada` (2 NPC `_Desorientada`) + `IInteractuable` |
| Rescatar ≥ 3 atrapados con E | `Assets/Scripts/Simulacro/PersonaAtrapada.cs`, `Assets/Scripts/Interaccion/InteraccionJugador.cs`, `IInteractuable.cs` |
| Misión extra | `PulsadorAlarma.cs`, `PuertaCortahumo.cs`, `VerificadorAula.cs` (`Assets/Scripts/Simulacro/`) |
| Pantalla de resultados (tiempo, salvados, misiones, éxito/fracaso, reinicio) | `Assets/Scripts/UI/PantallaResultados.cs` + `GestorSimulacro.cs` (`Panel_Resultados`) |
| HUD de misiones e indicaciones | `Assets/Scripts/UI/HudSimulacro.cs` (`Canvas_HUD`) |
| Agacharse | `Assets/Scripts/ControladorPrimeraPersona.cs` (`EstaAgachado`, comprueba el techo) |
| **Extintor** (recoger, rayo y partículas, solo fuegos pequeños) | `Assets/Scripts/Emergencia/Extintor.cs`, `Fuego.cs` (`esFuegoPequeno`, `vidaFuego`, `Apagar`) |
| **Propagación de fuego y humo** (corrutinas, más daño de pie que agachado) | `PropagadorIncendio.cs`, `ZonaHumo.cs`, `SaludJugador.RecibirDanoHumo`, `HumoAmbiente.cs` |
| **Ruta bloqueada** (NavMeshObstacle con carve) | `Assets/Scripts/Emergencia/BloqueoRuta.cs` (`BloqueoRuta_SalidaSur`), los NPC cambian de salida |
| **Señalización con Shader Graph** (3 estados) | `Assets/Shaders/SG_SenalSalida.shadergraph` (`_Estado`: 0 normal, 1 emergencia, 2 bloqueada), `Assets/Materiales/M_SenalSalida.mat`, `SenalSalida.cs` |
| **Iluminación de emergencia** (corte de luces normales) | `ControladorIluminacionEmergencia.cs`, `LucesAlarma.cs`, `Assets/Audio/Alarma.wav` |
| Repositorio con historial real | Git: commits pequeños por funcionalidad |
| Ejecutable, README y video | Build de Windows (ver arriba), este README; el video se graba después de las pruebas |

## Estructura de scripts
- `Assets/Scripts/` – `ControladorPrimeraPersona`, `LimiteEscenario`
- `Assets/Scripts/Interaccion/` – `IInteractuable`, `InteraccionJugador`
- `Assets/Scripts/Simulacro/` – `GestorSimulacro`, `ZonaSegura`, `PersonaAtrapada`, `PulsadorAlarma`, `PuertaCortahumo`, `VerificadorAula`
- `Assets/Scripts/Emergencia/` – `Fuego`, `Extintor`, `ZonaHumo`, `PropagadorIncendio`, `BloqueoRuta`, `SenalSalida`, `ControladorIluminacionEmergencia`, `LucesAlarma`, `HumoAmbiente`, `PersonaEvacuando`, `SaludJugador`, `GestorEmergencia` (versión de clase)
- `Assets/Scripts/UI/` – `HudSimulacro`, `PantallaResultados`
- `Assets/Editor/` – `ConstruirEscenarioFICCT`
