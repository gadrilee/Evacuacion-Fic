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
        MostrarAviso("Simulacro FICCT - Módulo 236. Explora el Piso 1; espera la alarma o usa el pulsador.");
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
                textoTiempo.text = "Clases normales" + (g.SegundosParaAlarma > 0f ? "" : "");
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
            sb.AppendLine("<b>MISIONES</b>");
            sb.AppendLine(Check(g.PersonasRescatadas >= g.PersonasAtrapadasObjetivo) + " Rescatar atrapados: " + g.PersonasRescatadas + "/" + g.PersonasAtrapadasObjetivo);
            sb.AppendLine("<size=80%>Misiones extra (mín. " + g.MisionesExtraObjetivo + "):</size>");
            foreach (var m in g.MisionesExtra) sb.AppendLine("  " + Check(m.Value) + " " + m.Key);
            sb.AppendLine(Check(false) + " Llegar al punto de encuentro (patio)");
            sb.Append("<size=80%>Evacuados: " + g.EvacuadosNPC + "/" + g.TotalNPC + "</size>");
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

        if (textoIndicacion != null) textoIndicacion.text = interaccion != null ? interaccion.TextoIndicacion : "";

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
