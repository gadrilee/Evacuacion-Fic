using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// HUD del simulacro: lista de misiones, cronómetro, estado del jugador (agachado, humo,
// extintor), indicación de interacción [E] y avisos temporales.
public class HudSimulacro : MonoBehaviour
{
    [SerializeField] TMP_Text textoMisiones;
    [SerializeField] TMP_Text textoTiempo;
    [SerializeField] TMP_Text textoEstado;
    [SerializeField] TMP_Text textoIndicacion;
    [SerializeField] TMP_Text textoAviso;
    [SerializeField] GameObject bannerEmergencia;
    [SerializeField] GameObject fondoIndicacion;
    [SerializeField] GameObject fondoAviso;
    [SerializeField] InteraccionJugador interaccion;
    [SerializeField] ControladorPrimeraPersona controlador;
    [SerializeField] SaludJugador salud;
    [SerializeField] float segundosAviso = 4f;

    float tiempoAviso;
    readonly StringBuilder sb = new StringBuilder();

    void Start()
    {
        if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.AlAvisar += MostrarAviso;
        if (bannerEmergencia != null) bannerEmergencia.SetActive(false);
        if (textoAviso != null) textoAviso.text = "";
        MostrarAviso("Simulacro FICCT - Módulo 236. Sigue el panel SIGUIENTE PASO y la flecha amarilla.");
        ActualizarLeyendaControles();
    }

    // La leyenda de controles está guardada en la escena; aquí se agrega el salto sin regenerarla.
    static void ActualizarLeyendaControles()
    {
        foreach (TMP_Text txt in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (txt.gameObject.name != "Texto_Controles" || txt.text.Contains("saltar")) continue;
            txt.text = txt.text.Replace("</color> correr", "</color> correr  ·  <color=#FFD54A>Espacio</color> saltar");
        }
    }

    void OnDestroy()
    {
        if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.AlAvisar -= MostrarAviso;
    }

    public void MostrarAviso(string mensaje)
    {
        if (textoAviso == null) return;
        textoAviso.text = mensaje;
        tiempoAviso = segundosAviso;
    }

    void Update()
    {
        GestorSimulacro g = GestorSimulacro.Instancia;
        if (g == null) return;

        // Cronómetro
        if (textoTiempo != null)
        {
            if (g.Estado == EstadoSimulacro.Normal)
                textoTiempo.text = "CLASES NORMALES  ·  alarma en " + Formato(g.SegundosParaAlarma);
            else
            {
                float t = g.TiempoEmergencia;
                string s = "EVACUACIÓN  " + Formato(t);
                if (g.TiempoLimite > 0f) s += "  (límite " + Formato(g.TiempoLimite) + ")";
                textoTiempo.text = s;
            }
        }

        if (bannerEmergencia != null) bannerEmergencia.SetActive(g.Estado == EstadoSimulacro.Emergencia && Mathf.PingPong(Time.time, 1f) > 0.3f);

        // Misiones
        if (textoMisiones != null)
        {
            sb.Clear();
            sb.AppendLine("<b><color=#FFD54A>MISIONES</color></b>");
            sb.AppendLine("<size=125%><b><color=#FFD700>PUNTAJE: " + g.PuntajeTotal + " pts</color></b></size> <color=#BBBBBB><size=80%>(máx. " + g.PuntajeMaximo + ")</size></color>");
            int total = Mathf.Max(g.PersonasAtrapadasTotales, g.PersonasAtrapadasObjetivo);
            sb.AppendLine(Check(g.PersonasRescatadas >= g.PersonasAtrapadasObjetivo) + " Rescatar atrapados: " + g.PersonasRescatadas + "/" + total + " (mín. " + g.PersonasAtrapadasObjetivo + ")");
            if (g.AtrapadosDe(TipoPersonaje.Decano) > 0)
                sb.AppendLine("   " + Check(g.RescatadosDe(TipoPersonaje.Decano) >= g.AtrapadosDe(TipoPersonaje.Decano)) + " <color=#FFD700>* Decano Miguel Peinado (+500)</color>");
            sb.AppendLine("<color=#9FC3FF>Misiones extra (mín. " + g.MisionesExtraObjetivo + "): " + g.MisionesExtraCompletadas + " hecha(s)</color>");
            foreach (var m in g.MisionesExtra) sb.AppendLine("   " + Check(m.Value) + " " + m.Key);
            sb.AppendLine(Check(g.Estado == EstadoSimulacro.Victoria) + " Llegar al punto de encuentro (cancha)");
            sb.Append("<color=#BBBBBB>Evacuados: " + g.EvacuadosNPC + "/" + g.TotalNPC + "</color>");
            textoMisiones.text = sb.ToString();
        }

        // Estado del jugador
        if (textoEstado != null)
        {
            sb.Clear();
            if (controlador != null) sb.Append(controlador.EstaAgachado ? "AGACHADO (C)" : "De pie (C para agacharse)");
            if (salud != null && salud.EnHumo) sb.Append(controlador != null && controlador.EstaAgachado ? "   <color=#BBBBBB>Humo: daño reducido</color>" : "   <color=#FF6666>¡HUMO! Agáchate</color>");
            Extintor e = Extintor.EnMano;
            if (e != null) sb.Append("\nExtintor: " + Mathf.RoundToInt(e.CargaNormalizada * 100f) + "%" + (e.Rociando ? "  (rociando)" : "  [Clic izq / F]"));
            textoEstado.text = sb.ToString();
        }

        if (textoIndicacion != null)
        {
            string ind = interaccion != null ? interaccion.TextoIndicacion : "";
            if (ind.Length == 0 && g.EsperandoDecision) ind = "[T] Terminar y ver puntaje  ·  o vuelve por más atrapados";
            textoIndicacion.text = ind;
        }
        if (fondoIndicacion != null) fondoIndicacion.SetActive(textoIndicacion != null && textoIndicacion.text.Length > 0);
        if (fondoAviso != null) fondoAviso.SetActive(textoAviso != null && textoAviso.text.Length > 0);

        if (textoAviso != null && tiempoAviso > 0f)
        {
            tiempoAviso -= Time.deltaTime;
            if (tiempoAviso <= 0f) textoAviso.text = "";
        }
    }

    static string Check(bool hecho) => hecho ? "<color=#4CFF6A>[X]</color>" : "[ ]";

    static string Formato(float segundos)
    {
        int s = Mathf.FloorToInt(segundos);
        return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
    }
}
