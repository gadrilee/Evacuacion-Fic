using UnityEngine;
using UnityEngine.AI;

// Punto de control de un aula: durante la emergencia el jugador verifica
// que no quede nadie dentro. Si el aula está vacía completa la misión extra.
public class VerificadorAula : MonoBehaviour, IInteractuable
{
    [SerializeField] string nombreAula = "Aula 236-12";
    [SerializeField] BoxCollider zonaAula;
    [SerializeField] Renderer indicador;

    bool verificada;

    public string NombreMision => "Verificar que el " + nombreAula + " esté vacía";
    public string TextoInteraccion => "Verificar " + nombreAula;
    public bool PuedeInteractuar => !verificada;

    void Start()
    {
        if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.RegistrarMisionExtra(NombreMision);
    }

    public void Interactuar(GameObject jugador)
    {
        GestorSimulacro gestor = GestorSimulacro.Instancia;
        if (gestor == null || verificada) return;
        if (gestor.Estado != EstadoSimulacro.Emergencia)
        {
            gestor.Avisar("La verificación del aula se hace durante la evacuación.");
            return;
        }

        int quedan = ContarPersonasDentro();
        if (quedan > 0)
        {
            gestor.Avisar("Aún quedan " + quedan + " persona(s) en el " + nombreAula + ". Guíalas o espera a que salgan.");
            return;
        }

        verificada = true;
        if (indicador != null) indicador.material.color = new Color(0.1f, 0.8f, 0.2f);
        gestor.CompletarMisionExtra(NombreMision);
    }

    int ContarPersonasDentro()
    {
        if (zonaAula == null) return 0;
        Bounds b = zonaAula.bounds;
        int n = 0;
        foreach (NavMeshAgent agente in FindObjectsByType<NavMeshAgent>())
        {
            // Solo cuentan quienes siguen dentro y aún no evacuaron (los atrapados se rescatan aparte).
            if (agente.GetComponent<PersonaAtrapada>() != null) continue;
            if (b.Contains(agente.transform.position + Vector3.up * 0.5f)) n++;
        }
        return n;
    }
}
