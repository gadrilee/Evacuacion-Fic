using UnityEngine;
using UnityEngine.AI;

// Estudiante o docente con NavMeshAgent.
// Antes de la alarma pasea entre puntos (aulas y pasillo). Con la alarma evacúa
// hacia una salida y luego al punto de encuentro, con velocidad y ruta variadas.
// Si es "desorientada", se queda quieta en pánico hasta que el jugador la guía con E.
[RequireComponent(typeof(NavMeshAgent))]
public class PersonaEvacuando : MonoBehaviour, IInteractuable
{
    enum Estado { Patrullando, Reaccionando, Desorientada, HaciaSalida, HaciaEncuentro, AFsalvo }

    [SerializeField] Transform puntoEncuentro;
    [SerializeField] Transform cuerpo;
    [SerializeField] float alturaRebote = 0.12f;
    [SerializeField] float pasosPorSegundo = 3f;

    [Header("Antes de la alarma")]
    [SerializeField] Transform[] puntosPatrulla;
    [SerializeField] float velocidadPaseo = 1.3f;
    [SerializeField] Vector2 pausaPatrulla = new Vector2(2f, 6f);

    [Header("Evacuación")]
    [SerializeField] Transform[] salidas;
    [SerializeField] int salidaPreferida;
    [SerializeField] float velocidadEvacuacion = 4.5f;
    [SerializeField] Vector2 retrasoReaccion = new Vector2(0.3f, 2.5f);
    [SerializeField] float intervaloRecalculo = 1.5f;

    [Header("Persona desorientada")]
    [SerializeField] bool esDesorientada;
    [SerializeField] GameObject indicadorAyuda;

    NavMeshAgent agente;
    Vector3 positionCuerpo;
    Estado estado = Estado.Patrullando;
    float temporizador;
    int salidaActual;
    float proximoRecalculo;

    public string TextoInteraccion => "Guiar a la persona desorientada hacia la salida";
    public bool PuedeInteractuar => estado == Estado.Desorientada;
    public bool EsDesorientada => esDesorientada;

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        positionCuerpo = cuerpo != null ? cuerpo.localPosition : Vector3.zero;
        if (indicadorAyuda != null) indicadorAyuda.SetActive(false);
    }

    void Start()
    {
        GestorSimulacro gestor = GestorSimulacro.Instancia;
        if (gestor != null)
        {
            gestor.RegistrarNPC();
            gestor.AlCambiarEstado += AlCambiarEstado;
        }
        BloqueoRuta.AlBloquearRuta += AlBloquearRuta;
        agente.speed = velocidadPaseo;
        temporizador = Random.Range(0f, pausaPatrulla.y);
        IgnorarColisionConJugador();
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

    void OnDestroy()
    {
        BloqueoRuta.AlBloquearRuta -= AlBloquearRuta;
        if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.AlCambiarEstado -= AlCambiarEstado;
    }

    void AlCambiarEstado(EstadoSimulacro nuevo)
    {
        if (nuevo == EstadoSimulacro.Emergencia) Evacuar();
    }

    // Se puede llamar también desde un UnityEvent (como en la versión de clase).
    public void Evacuar()
    {
        if (estado != Estado.Patrullando) return;
        if (esDesorientada)
        {
            estado = Estado.Desorientada;
            if (agente.isOnNavMesh) agente.ResetPath();
            if (indicadorAyuda != null) indicadorAyuda.SetActive(true);
            return;
        }
        estado = Estado.Reaccionando;
        temporizador = Random.Range(retrasoReaccion.x, retrasoReaccion.y);
    }

    public void Interactuar(GameObject jugador)
    {
        if (estado != Estado.Desorientada) return;
        if (indicadorAyuda != null) indicadorAyuda.SetActive(false);
        if (GestorSimulacro.Instancia != null)
        {
            GestorSimulacro.Instancia.RegistrarGuiada();
            GestorSimulacro.Instancia.Avisar("La persona reaccionó y evacúa contigo.");
        }
        // Va hacia la salida más cercana al jugador.
        salidaPreferida = SalidaMasCercana(jugador.transform.position, -1);
        IrASalida(salidaPreferida);
    }

    void Update()
    {
        AnimarCuerpo();
        if (!agente.isOnNavMesh) return;

        switch (estado)
        {
            case Estado.Patrullando: Patrullar(); break;
            case Estado.Reaccionando:
                temporizador -= Time.deltaTime;
                if (temporizador <= 0f) IrASalida(salidaPreferida);
                break;
            case Estado.Desorientada:
                // Gira sobre sí misma en pánico.
                transform.Rotate(0f, Mathf.Sin(Time.time * 2f) * 90f * Time.deltaTime, 0f);
                break;
            case Estado.HaciaSalida:
                RevisarRuta();
                if (Llego(1.5f) || ZonaSegura.Contiene(transform.position)) IrAlEncuentro();
                break;
            case Estado.HaciaEncuentro:
                RevisarRuta();
                if (ZonaSegura.Contiene(transform.position))
                {
                    estado = Estado.AFsalvo;
                    if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.RegistrarEvacuado();
                }
                break;
        }
    }

    void Patrullar()
    {
        if (puntosPatrulla == null || puntosPatrulla.Length == 0) return;
        if (agente.pathPending || !Llego(0.5f)) return;
        temporizador -= Time.deltaTime;
        if (temporizador > 0f) return;
        temporizador = Random.Range(pausaPatrulla.x, pausaPatrulla.y);
        Transform destino = puntosPatrulla[Random.Range(0, puntosPatrulla.Length)];
        if (destino != null) agente.SetDestination(destino.position + new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)));
    }

    void IrASalida(int indice)
    {
        agente.speed = velocidadEvacuacion;
        agente.isStopped = false;
        if (salidas == null || salidas.Length == 0 || salidas[Mathf.Clamp(indice, 0, salidas.Length - 1)] == null)
        {
            IrAlEncuentro();
            return;
        }
        salidaActual = Mathf.Clamp(indice, 0, salidas.Length - 1);
        estado = Estado.HaciaSalida;
        agente.SetDestination(salidas[salidaActual].position);
    }

    void IrAlEncuentro()
    {
        estado = Estado.HaciaEncuentro;
        agente.speed = velocidadEvacuacion;
        if (puntoEncuentro != null)
        {
            Vector2 desvio = Random.insideUnitCircle * 6f;
            agente.SetDestination(puntoEncuentro.position + new Vector3(desvio.x, 0f, desvio.y));
        }
    }

    // Cada cierto tiempo comprueba si la ruta quedó cortada (camino parcial) y cambia de salida.
    void RevisarRuta()
    {
        if (Time.time < proximoRecalculo || agente.pathPending) return;
        proximoRecalculo = Time.time + intervaloRecalculo;
        if (agente.pathStatus != NavMeshPathStatus.PathComplete)
        {
            if (estado == Estado.HaciaSalida) IrASalida(SalidaMasCercana(transform.position, salidaActual));
            else agente.SetDestination(agente.destination);
        }
    }

    void AlBloquearRuta(BloqueoRuta bloqueo)
    {
        if (salidas == null) return;
        int indiceBloqueado = System.Array.IndexOf(salidas, bloqueo.SalidaBloqueada);
        if (indiceBloqueado < 0) return;

        // Nadie más elegirá esa salida.
        if (salidaPreferida == indiceBloqueado) salidaPreferida = SalidaMasCercana(transform.position, indiceBloqueado);
        if (estado == Estado.HaciaSalida && salidaActual == indiceBloqueado)
        {
            IrASalida(SalidaMasCercana(transform.position, indiceBloqueado));
        }
        else if (agente.isOnNavMesh && agente.hasPath)
        {
            agente.SetDestination(agente.destination);   // fuerza a recalcular con el nuevo carving
        }
    }

    int SalidaMasCercana(Vector3 desde, int excluir)
    {
        int mejor = 0;
        float mejorDistancia = float.MaxValue;
        for (int i = 0; i < salidas.Length; i++)
        {
            if (i == excluir || salidas[i] == null) continue;
            float d = (salidas[i].position - desde).sqrMagnitude;
            if (d < mejorDistancia) { mejorDistancia = d; mejor = i; }
        }
        return mejor;
    }

    bool Llego(float margen)
    {
        return !agente.pathPending && agente.remainingDistance <= margen;
    }

    void AnimarCuerpo()
    {
        if (cuerpo == null) return;
        float rapidez = agente.speed > 0f ? agente.velocity.magnitude / agente.speed : 0f;
        float rebote = Mathf.Abs(Mathf.Sin(Time.time * pasosPorSegundo * Mathf.PI)) * alturaRebote * rapidez;
        cuerpo.localPosition = positionCuerpo + Vector3.up * rebote;
    }
}
