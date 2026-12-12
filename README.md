# Simulacro de Incendio FICCT – UAGRM (Módulo 236)

**Alumno:** Gabriel Mamani Sandoval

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

## Generar y ejecutar el ejecutable (Windows)
- **Ejecutar:** abrir `Builds/SimulacroFICCT.exe` (doble clic, Windows 64 bits). No muevas el .exe fuera de su carpeta: necesita `SimulacroFICCT_Data` y las DLL que lo acompañan. Si no tienes la carpeta `Builds/`, descarga el ZIP de *Releases* del repositorio.
- **Generar:** File > Build Profiles > Windows > comprobar que `Scenes/Escenario` está en la lista > **Build** en `Builds/SimulacroFICCT.exe` (la carpeta `Builds/` está ignorada por Git por su tamaño).
  Por consola: `Unity.exe -batchmode -quit -projectPath . -buildWindows64Player Builds\SimulacroFICCT.exe`.

## Video demo (flujos de fracaso y éxito)


https://github.com/user-attachments/assets/17f1c51d-dac2-4e37-b387-a733ec18283d



[▶ Ver el video completo: `Demo/SimulacroFICCT_Demo.mp4`](Demo/SimulacroFICCT_Demo.mp4) 
El video muestra en una sola toma continua los dos flujos del simulacro:

1. **Flujo de fracaso / muerte:** se activa el pulsador de alarma del Piso 1 (suena la sirena y se enciende el incendio), el jugador entra de pie al fuego del basurero, la vida baja a 0 y aparece la **pantalla de resultados de FRACASO** ("Te quemaste: el fuego te alcanzó"); después se reinicia el simulacro.
2. **Flujo de éxito (todas las misiones):** activar el **pulsador de alarma**, recoger el **extintor** y apagar el fuego pequeño del Piso 1, rescatar a **Ana** (baño de mujeres, Piso 1), **verificar que el Aula 236-12 esté vacía**, rescatar a **Luis** (Aula 236-25, Piso 2) y a la **Docente Rosa** (Lab. de Cómputo 1, Piso 4, avanzando agachado en el humo), **cerrar la puerta cortahumo** del laboratorio y evacuar con los 3 rescatados a la **cancha de fútbol (punto de encuentro)** hasta la **pantalla de ÉXITO** (3/3 rescatados, 3/3 misiones extra).

## Novedades finales (v4)
- **Personajes caricatura:** cabeza redonda, ojos ovalados, 4 expresiones (alegre, sorprendido, preocupado, neutro), poleras de 12 colores, distintos tonos de piel y pantalón, brazos y piernas animados al caminar y gesto de pedir ayuda en atrapados y desorientados.
- **Minimapa interactivo a la derecha:** plano 2D del piso actual y de la cancha, flecha rotatoria del jugador, marcadores de atrapados, misiones, extintor y cancha (con ▲/▼ si están en otro piso) y el objetivo actual pulsando.
- **Guía `SIGUIENTE PASO`:** panel paso a paso (pulsador, atrapados más cercanos, misión extra, cancha) con distancia, indicación de subir o bajar por las escaleras, flecha que sigue la ruta del NavMesh y baliza flotante sobre el objetivo.
- **HUD legible:** fondos negros semitransparentes con borde detrás de misiones, tiempo, vida, controles, el aviso `[E]` y los mensajes.
- **NavMesh corregido:** los NPC ya no atraviesan muros ni saltan entre pisos (radio 0,35 m, vóxel 0,1, sin caídas entre niveles).
- **Jugabilidad:** atrapados más rápidos, reaparecen detrás del jugador si quedan a más de 14 m y el alcance de `[E]` es de 3,2 m.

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
- La alarma suena sola a los 25 s (detector de humo) o antes si usas el **pulsador** del Piso 1.
- **Obligatorio:** rescatar a las **3 personas atrapadas** (Piso 1 baño de mujeres del fondo, Piso 2 Aula 236-25, Piso 4 Laboratorio de Cómputo 1): mírala, pulsa E y te seguirá hasta la cancha.
- **Misiones extra (mínimo 1):** activar el pulsador de alarma, cerrar la puerta cortahumo del Laboratorio de Cómputo 1 (Piso 4) para que el humo no invada el pasillo, verificar que el Aula 236-12 (Piso 1) quedó vacía.
- **Opcional:** guiar a las 2 personas desorientadas (esfera amarilla), apagar fuegos pequeños con el extintor.
- **Éxito:** llegas al punto de encuentro (cancha de fútbol a la derecha del módulo) con los 3 rescatados y al menos 1 misión extra.
- **Fracaso:** mueres por fuego o humo, se acaba el tiempo (7 min) o llegas sin cumplir los objetivos.
- La pantalla final muestra el tiempo, las personas salvadas, las misiones y el resultado, con botón **Reiniciar**.

## Escenario (Módulo 236)
Réplica del Módulo 236 de la FICCT (UAGRM, Av. Busch, Santa Cruz de la Sierra, Bolivia), basada en fotos y descripción de campo
y en fotos oficiales de la FICCT. Bloque rectangular de 66 × 24 m con **5 niveles** (Planta Baja y Pisos 1 a 4, de 3,3 m cada uno),
**azotea plana con parapeto** y fachada de **hormigón blanco con retícula/brise-soleil** (aletas verticales y losas horizontales)
que enmarca **ventanas reales con vidrio transparente** en todos los pisos, un **paño vertical rojo**, letrero `MÓDULO 236 - FICCT`,
escudos FICCT y UAGRM y el lema *"¡Transparente y Emprendedora!"* (paleta azul marino, blanco y rojo).

**Exterior.** El frente es el lado corto: canaleta cruzada por un **puentecito** (rampa beige a la izquierda y 2 escalones a la derecha),
setos verdes a ambos lados, **pórtico de doble altura** con 2 columnas grises y las banderas de **Santa Cruz** y **Bolivia**, y encima
el **balcón abierto del Piso 1** (baranda metálica con pasamanos de madera). A la izquierda está el **parqueo** de ladrillo rojizo con autos,
vereda, **pasillo techado** metálico a dos aguas, bolardos amarillos y palmeras; a la derecha la **cancha de fútbol**, que es el punto de encuentro.

**Planta Baja.** Al entrar: sillas de espera, pizarrón café, pantalla, tachos azul/rojo y escudos. A la derecha la **Sala de Docentes**;
al frente el hall con las ventanillas de **CAJAS**; a la izquierda el **Centro Interno de Sistemas**; bajo las gradas la **caseta del
encargado de llaves** y frente a ella el **ascensor** (en la misma posición en los 5 niveles).

**Pisos superiores.** Al subir las gradas queda el ascensor al frente; a la izquierda el **pasillo largo** con aulas/laboratorios a ambos lados y
los **baños al fondo** (izquierda hombres, derecha mujeres); a la derecha (lado del frente) los ambientes de cada piso:

| Nivel | Lado del frente (derecha al subir) | Pasillo largo (izquierda al subir) |
|---|---|---|
| Planta Baja | Hall de ingreso, Sala de Docentes | Centro Interno de Sistemas, Cajas, salida de emergencia a la cancha, Aulas 236-01 a 236-04, baños |
| Piso 1 | **Balcón** abierto, **CPD**, sala de reuniones | Aulas 236-11 a 236-16 (mobiliario **azul y blanco**), baños |
| Piso 2 | **Direcciones de Carrera** (Informática y Sistemas) | Aulas 236-21 a 236-26 (azul y blanco), baños |
| Piso 3 | Dirección de Carrera Redes y Telecom., oficinas | Aulas 236-31 a 236-36 (**mesas y sillas individuales café**), baños |
| Piso 4 | **Auditorio** (parquet en cuadros, telón rojo, cortinas azul marino, sillas plásticas blancas, mesa con mantel azul) | **Laboratorios con iMac** (Cómputo 1, 2, 3 y Redes y Telecom.), baños |

Las gradas son de terrazo con pasamanos metálicos, conectan los 5 niveles con `NavMeshLink` y tienen ventanas amplias.
La iluminación de día es luminosa (sol, luz ambiente tricolor, ventanas reales y luces de techo); al sonar la alarma se cortan las
luces normales, se atenúa el ambiente y quedan las luces de emergencia y balizas.
Hay 3 salidas: la **principal** por el puentecito, la **salida de emergencia lateral** directa a la cancha y la **trasera** al fondo del
pasillo de PB, que se bloquea con escombros y fuego durante la emergencia (`BloqueoRuta`). El incendio empieza en el Laboratorio de
Cómputo 1 (Piso 4). El punto de encuentro es la cancha de fútbol (`ZonaSegura`).

## Trazabilidad de requerimientos
| Requerimiento del enunciado | Implementación |
|---|---|
| Ambiente FICCT con varios pisos, aulas, laboratorio, escaleras y patio | `Assets/Editor/ConstruirEscenarioFICCT.cs` (`Distribucion`, `ConstruirPiso`, `FranjaFrontal`, `HallYEscalera`, `Ascensor`, `Auditorio`, `FachadaExterior`, `Exterior`, `Banos`, `Escalera`, `Techo`, `PatioYZonaSegura`) → objetos `Modulo236_FICCT`, `Cancha_Futbol_PuntoEncuentro` |
| ≥ 2 salidas (una de emergencia) | `Salida_Frontal_Principal`, `Salida_Este_Emergencia_Cancha`, `Salida_Trasera` (builder) |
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
| **Ruta bloqueada** (NavMeshObstacle con carve) | `Assets/Scripts/Emergencia/BloqueoRuta.cs` (`BloqueoRuta_SalidaTrasera`), los NPC cambian de salida |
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
