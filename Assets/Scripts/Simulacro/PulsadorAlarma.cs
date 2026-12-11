using UnityEngine;

// Pulsador manual de alarma. Si aún no hay emergencia, la inicia;
// si ya empezó, confirma la alarma. En ambos casos completa la misión extra.
public class PulsadorAlarma : MonoBehaviour, IInteractuable
{
    public const string NombreMision = "Activar el pulsador de alarma";

    [SerializeField] Renderer boton;
    [SerializeField] Color colorPulsado = new Color(0.3f, 0.05f, 0.05f);
    [SerializeField] AudioSource sonido;

    bool usado;

    public string TextoInteraccion =>
        GestorSimulacro.Instancia != null && GestorSimulacro.Instancia.Estado == EstadoSimulacro.Normal
            ? "Activar pulsador de alarma"
            : "Confirmar alarma con el pulsador";

    public bool PuedeInteractuar => !usado;

    void Start()
    {
        if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.RegistrarMisionExtra(NombreMision);
    }

    public void Interactuar(GameObject jugador)
    {
        if (usado) return;
        usado = true;
        if (boton != null)
        {
            boton.material.color = colorPulsado;
            boton.transform.localPosition += Vector3.forward * 0.02f;
        }
        if (sonido != null) sonido.Play();

        GestorSimulacro gestor = GestorSimulacro.Instancia;
        if (gestor == null) return;
        if (gestor.Estado == EstadoSimulacro.Normal) gestor.IniciarEmergencia("Pulsador manual del Piso 1");
        gestor.CompletarMisionExtra(NombreMision);
    }
}
