using UnityEngine;
using UnityEngine.AI;

// Persona herida o atrapada. Con E empieza a seguir al jugador (NavMeshAgent)
// hasta llegar a la ZonaSegura, donde cuenta como rescatada.
[RequireComponent(typeof(NavMeshAgent))]
public class PersonaAtrapada : MonoBehaviour, IInteractuable
{
    enum Estado { Atrapada, Siguiendo, Rescatada }

    [SerializeField] string nombrePersona = "Estudiante herido";
    [SerializeField] Transform cuerpo;
    [SerializeField] GameObject indicadorAyuda;
    [SerializeField] float distanciaSeguimiento = 2.2f;
    [SerializeField] float velocidad = 3.6f;
    [SerializeField] Transform puntoEncuentro;

    NavMeshAgent agente;
    Transform jugador;
    Estado estado = Estado.Atrapada;
    float proximoRecalculo;
    Quaternion rotacionCuerpo;
    Vector3 posicionCuerpo;

    public string TextoInteraccion => "Ayudar a " + nombrePersona;
    public bool PuedeInteractuar => estado == Estado.Atrapada;

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        agente.speed = velocidad;
        if (cuerpo != null)
        {
            rotacionCuerpo = cuerpo.localRotation;
            posicionCuerpo = cuerpo.localPosition;
        }
    }

    void Start()
    {
        if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.RegistrarPersonaAtrapada();
        agente.isStopped = true;
    }

    public void Interactuar(GameObject quien)
    {
        if (estado != Estado.Atrapada) return;
        jugador = quien.transform;
        estado = Estado.Siguiendo;
        agente.isStopped = false;
        if (indicadorAyuda != null) indicadorAyuda.SetActive(false);
        if (cuerpo != null) { cuerpo.localRotation = rotacionCuerpo; cuerpo.localPosition = posicionCuerpo; }
        if (GestorSimulacro.Instancia != null)
        {
            GestorSimulacro.Instancia.SeguidorIniciado();
            GestorSimulacro.Instancia.Avisar(nombrePersona + " te sigue. Llévalo al punto de encuentro del patio.");
        }
    }

    void Update()
    {
        switch (estado)
        {
            case Estado.Atrapada:
                // Se agacha y tiembla pidiendo ayuda.
                if (cuerpo != null)
                {
                    float temblor = Mathf.Sin(Time.time * 25f) * 2f;
                    cuerpo.localRotation = rotacionCuerpo * Quaternion.Euler(35f, temblor, 0f);
                    cuerpo.localPosition = posicionCuerpo + Vector3.down * 0.35f;
                }
                if (indicadorAyuda != null)
                {
                    indicadorAyuda.transform.localPosition = new Vector3(0f, 2.3f + Mathf.Sin(Time.time * 3f) * 0.1f, 0f);
                }
                break;

            case Estado.Siguiendo:
                Seguir();
                if (ZonaSegura.Contiene(transform.position))
                {
                    estado = Estado.Rescatada;
                    if (puntoEncuentro != null && agente.isOnNavMesh)
                    {
                        agente.SetDestination(puntoEncuentro.position + Random.insideUnitSphere.normalized * 3f);
                    }
                    if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.PersonaRescatada(nombrePersona);
                }
                break;
        }
    }

    void Seguir()
    {
        if (jugador == null || !agente.isOnNavMesh || Time.time < proximoRecalculo) return;
        proximoRecalculo = Time.time + 0.25f;
        float distancia = Vector3.Distance(transform.position, jugador.position);
        if (distancia > distanciaSeguimiento)
        {
            agente.isStopped = false;
            agente.SetDestination(jugador.position);
        }
        else
        {
            agente.isStopped = true;
        }
    }
}
