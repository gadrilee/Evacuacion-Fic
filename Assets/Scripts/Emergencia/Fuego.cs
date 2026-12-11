using UnityEngine;
 
// Un foco de fuego. Está apagado hasta que empieza la emergencia.
// Encendido, quema al jugador que entra en su zona.
// Los fuegos pequeños se apagan con el extintor; los grandes no.
public class Fuego : MonoBehaviour
{
    [Header("Partes del fuego")]
    [SerializeField] ParticleSystem llamas;
    [SerializeField] ParticleSystem humo;
    [SerializeField] Light luz;
    [SerializeField] AudioSource sonido;
 
    [Header("Luz")]
    [SerializeField] float intensidadLuz = 3f;
    [SerializeField] float velocidadParpadeo = 8f;

    [Header("Extinción")]
    [SerializeField] bool esFuegoPequeno = true;
    [SerializeField] float vidaFuego = 100f;   // "vida" que el extintor debe quitar
 
    bool encendido;
    float vidaActual;
    float escalaInicial = 1f;
    float ultimoAviso = -99f;
    SaludJugador jugadorDentro;   // el jugador, mientras esté dentro de la zona del fuego

    public bool EstaEncendido => encendido;
    public bool EsFuegoPequeno => esFuegoPequeno;
    public float VidaNormalizada => vidaFuego > 0f ? vidaActual / vidaFuego : 0f;
 
    void Awake()
    {
        if (luz != null) luz.enabled = false;
        vidaActual = vidaFuego;
        escalaInicial = transform.localScale.x;
    }

    public void Configurar(bool pequeno, float vida)
    {
        esFuegoPequeno = pequeno;
        vidaFuego = vida;
        vidaActual = vida;
    }
 
    // La llama el evento "Al Iniciar Emergencia" o el PropagadorIncendio.
    public void Encender()
    {
        if (encendido) return;
        encendido = true;
        vidaActual = vidaFuego;
        if (llamas != null) llamas.Play();
        if (humo != null) humo.Play();
        if (luz != null) luz.enabled = true;
        if (sonido != null) sonido.Play();
    }

    // El fuego crece con el tiempo (lo llama PropagadorIncendio).
    public void Crecer(float factor, float escalaMaxima)
    {
        if (!encendido) return;
        float escala = Mathf.Min(transform.localScale.x * factor, escalaInicial * escalaMaxima);
        transform.localScale = Vector3.one * escala;
        intensidadLuz *= Mathf.Sqrt(factor);
        vidaFuego *= factor;
        vidaActual *= factor;
    }

    // La llama el extintor cada cuadro que el chorro toca el fuego.
    // Devuelve true si el fuego recibió el chorro (solo los pequeños).
    public bool Apagar(float potencia)
    {
        if (!encendido) return false;
        if (!esFuegoPequeno)
        {
            if (Time.time - ultimoAviso > 3f && GestorSimulacro.Instancia != null)
            {
                ultimoAviso = Time.time;
                GestorSimulacro.Instancia.Avisar("¡Este fuego es demasiado grande para un extintor! Evacúa.");
            }
            return false;
        }

        vidaActual -= potencia;
        if (vidaActual <= 0f) Extinguir();
        return true;
    }

    void Extinguir()
    {
        encendido = false;
        jugadorDentro = null;
        if (llamas != null) llamas.Stop();
        if (humo != null) humo.Stop();
        if (luz != null) luz.enabled = false;
        if (sonido != null) sonido.Stop();
        if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.Avisar("Fuego pequeño apagado.");
    }
 
    void Update()
    {
        if (!encendido)
        {
            return;
        }
 
        // PerlinNoise da números entre 0 y 1 que cambian suave: la luz titila como una llama.
        // Mientras lo apagan, la llama se achica junto con su vida.
        float fraccion = Mathf.Clamp01(VidaNormalizada);
        float ruido = Mathf.PerlinNoise(Time.time * velocidadParpadeo, 0f);
        if (luz != null) luz.intensity = intensidadLuz * (0.6f + 0.4f * ruido) * Mathf.Lerp(0.2f, 1f, fraccion);
        if (llamas != null) llamas.transform.localScale = Vector3.one * Mathf.Lerp(0.25f, 1f, fraccion);
 
        // Mientras el jugador siga dentro, lo mantiene en llamas.
        if (jugadorDentro != null)
        {
            jugadorDentro.Prender();
        }
    }
 
    // Unity llama a estas dos funciones cuando algo entra o sale del Box Collider con Is Trigger.
    void OnTriggerEnter(Collider otro)
    {
        SaludJugador salud = otro.GetComponent<SaludJugador>();
        if (salud != null && encendido)
        {
            jugadorDentro = salud;
        }
    }

    void OnTriggerStay(Collider otro)
    {
        if (encendido && jugadorDentro == null) OnTriggerEnter(otro);
    }
 
    void OnTriggerExit(Collider otro)
    {
        if (otro.GetComponent<SaludJugador>() != null)
        {
            jugadorDentro = null;
        }
    }
}
