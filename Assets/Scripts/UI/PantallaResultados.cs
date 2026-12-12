using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Panel final: tiempo de evacuación, personas salvadas, misiones, Éxito/Fracaso y reinicio.
public class PantallaResultados : MonoBehaviour
{
    [SerializeField] GameObject panel;
    [SerializeField] TMP_Text titulo;
    [SerializeField] TMP_Text detalle;
    [SerializeField] Button botonReiniciar;
    [SerializeField] Behaviour[] desactivarAlTerminar;   // controlador, interacción...

    bool visible;

    void Awake()
    {
        if (panel != null) panel.SetActive(false);
        if (botonReiniciar != null) botonReiniciar.onClick.AddListener(Reiniciar);
    }

    void Start()
    {
        if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.AlTerminar += Mostrar;
    }

    void OnDestroy()
    {
        if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.AlTerminar -= Mostrar;
    }

    public void Mostrar(ResultadoSimulacro r)
    {
        visible = true;
        foreach (Behaviour b in desactivarAlTerminar) if (b != null) b.enabled = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (panel != null) panel.SetActive(true);

        if (titulo != null)
        {
            titulo.text = r.exito ? "ÉXITO" : "FRACASO";
            titulo.color = r.exito ? new Color(0.3f, 1f, 0.4f) : new Color(1f, 0.3f, 0.3f);
        }
        if (detalle != null)
        {
            var sb = new StringBuilder();
            sb.AppendLine(r.motivo);
            sb.AppendLine();
            sb.AppendLine("<size=160%><b><color=#FFD700>PUNTAJE FINAL: " + r.puntaje + " pts</color></b></size>  <size=85%><color=#BBBBBB>(máximo " + r.puntajeMaximo + ")</color></size>");
            foreach (TipoPersonaje t in PuntajePersonaje.OrdenPorPuntaje)
            {
                int n = r.rescatadosPorTipo != null && r.rescatadosPorTipo.TryGetValue(t, out int a) ? a : 0;
                int tot = r.atrapadosPorTipo != null && r.atrapadosPorTipo.TryGetValue(t, out int b) ? b : 0;
                int pts = PuntajePersonaje.Puntos(t);
                string col = t == TipoPersonaje.Decano ? "#FFD700" : "#FFFFFF";
                sb.AppendLine("<size=90%><color=" + col + ">" + PuntajePersonaje.Plural(t) + " ×" + pts + ": " + n + "/" + tot + "  ->  <b>" + (n * pts) + " pts</b></color></size>");
            }
            sb.AppendLine();
            int s = Mathf.FloorToInt(r.tiempoEvacuacion);
            sb.AppendLine("Tiempo de evacuación: " + (s / 60).ToString("00") + ":" + (s % 60).ToString("00"));
            sb.AppendLine("Personas atrapadas rescatadas: " + r.rescatadas + "/" + r.atrapadasTotales + " (mínimo " + r.rescatadasObjetivo + ")");
            sb.AppendLine("Personas desorientadas guiadas: " + r.guiadas);
            sb.AppendLine("Personas evacuadas (NPC): " + r.evacuadosNPC + "/" + r.totalNPC);
            sb.AppendLine("Personas salvadas en total: " + (r.rescatadas + r.evacuadosNPC));
            sb.AppendLine("Misiones extra: " + r.misionesExtra + "/" + r.misionesExtraTotales + " (mínimo " + r.misionesExtraObjetivo + ")");
            foreach (string m in r.misionesCompletadas) sb.AppendLine("   - " + m);
            sb.AppendLine();
            sb.Append("Pulsa REINICIAR o la tecla R para repetir el simulacro.");
            detalle.text = sb.ToString();
        }
    }

    void Update()
    {
        if (visible && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) Reiniciar();
    }

    public void Reiniciar()
    {
        if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.Reiniciar();
        else UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
    }
}
