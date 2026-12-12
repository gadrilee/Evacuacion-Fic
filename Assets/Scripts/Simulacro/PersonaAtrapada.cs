using UnityEngine;
using UnityEngine.AI;

// Persona herida o atrapada. Con E empieza a seguir al jugador (NavMeshAgent)
// hasta llegar a la ZonaSegura, donde cuenta como rescatada y suma puntos según su tipo.
[RequireComponent(typeof(NavMeshAgent))]
public class PersonaAtrapada : MonoBehaviour, IInteractuable
{
    enum Estado { Atrapada, Siguiendo, Rescatada }

    [SerializeField] string nombrePersona = "Estudiante herido";
    [SerializeField] TipoPersonaje tipo = TipoPersonaje.Estudiante;
    [SerializeField] string ubicacion = "";
    [SerializeField] Transform cuerpo;
    [SerializeField] GameObject indicadorAyuda;
    [SerializeField] Transform cartel;
    [SerializeField] float distanciaSeguimiento = 2.5f;   // se detiene a esta distancia para no tapar la cámara
    [SerializeField] float velocidad = 4.6f;
    [SerializeField] float distanciaReencuentro = 14f;
    [SerializeField] Transform puntoEncuentro;

    NavMeshAgent agente;
    Transform jugador;
    Estado estado = Estado.Atrapada;
    float proximoRecalculo;
    Quaternion rotacionCuerpo;
    Vector3 posicionCuerpo;

    public string NombrePersona => nombrePersona;
    public TipoPersonaje Tipo => tipo;
    public int Puntos => PuntajePersonaje.Puntos(tipo);
    public string Ubicacion => ubicacion;
    public string NombreCorto { get { int i = nombrePersona.IndexOf(" ("); return i > 0 ? nombrePersona.Substring(0, i) : nombrePersona; } }
    public bool Siguiendo => estado == Estado.Siguiendo;
    public bool Rescatada => estado == Estado.Rescatada;
    public string TextoInteraccion => "Ayudar a " + NombreCorto + " (+" + Puntos + " pts)";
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
        if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.RegistrarPersonaAtrapada(tipo);
        IgnorarColisionConJugador();
        // La escena guarda 2.2; se asegura al menos 2.5 m para que no se peguen a la cámara.
        distanciaSeguimiento = Mathf.Max(distanciaSeguimiento, 2.5f);
        agente.stoppingDistance = Mathf.Max(0.3f, distanciaSeguimiento - 0.6f);
        agente.isStopped = true;
    }

    public void Interactuar(GameObject quien)
    {
        if (estado != Estado.Atrapada) return;
        jugador = quien.transform;
        estado = Estado.Siguiendo;
        IgnorarColisionConJugador();
        agente.isStopped = false;
        if (indicadorAyuda != null) indicadorAyuda.SetActive(false);
        if (cuerpo != null) { cuerpo.localRotation = rotacionCuerpo; cuerpo.localPosition = posicionCuerpo; }
        if (GestorSimulacro.Instancia != null)
        {
            GestorSimulacro.Instancia.SeguidorIniciado();
            GestorSimulacro.Instancia.Avisar(NombreCorto + " te sigue (+" + Puntos + " pts al llegar). Llévalo al punto de encuentro en la cancha.");
        }
    }

    // Quita el bloqueo físico entre este personaje y el jugador, para que los que lo siguen
    // no lo acorralen en pasillos o laboratorios. El rayo de interacción [E] sigue detectando
    // el collider del personaje porque Physics.IgnoreCollision no afecta a los raycasts.
    void IgnorarColisionConJugador()
    {
        CharacterController jugadorCC = FindFirstObjectByType<CharacterController>();
        if (jugadorCC == null) return;
        foreach (Collider col in GetComponentsInChildren<Collider>(true))
        {
            if (col == jugadorCC || col is CharacterController) continue;
            Physics.IgnoreCollision(col, jugadorCC, true);
        }
    }

    void LateUpdate()
    {
        // El cartel con nombre y puntos siempre mira a la cámara.
        if (cartel == null) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 d = cartel.position - cam.transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.01f) cartel.rotation = Quaternion.LookRotation(d);
    }

    void Update()
    {
        switch (estado)
        {
            case Estado.Atrapada:
                if (cuerpo != null)
                {
                    float temblor = Mathf.Sin(Time.time * 25f) * 2f;
                    cuerpo.localRotation = rotacionCuerpo * Quaternion.Euler(0f, temblor, 0f);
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
                        agente.isStopped = false;
                        agente.SetDestination(puntoEncuentro.position + Random.insideUnitSphere.normalized * 3f);
                    }
                    if (cartel != null) cartel.gameObject.SetActive(false);
                    if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.PersonaRescatada(NombreCorto, tipo);
                }
                break;
        }
    }

    void Seguir()
    {
        if (jugador == null || !agente.isOnNavMesh || Time.time < proximoRecalculo) return;
        proximoRecalculo = Time.time + 0.25f;
        float distancia = Vector3.Distance(transform.position, jugador.position);
        if (distancia > distanciaReencuentro && NavMesh.SamplePosition(jugador.position - jugador.forward * 1.5f, out NavMeshHit h, 2f, NavMesh.AllAreas))
        {
            agente.Warp(h.position);
            distancia = Vector3.Distance(transform.position, jugador.position);
        }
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
