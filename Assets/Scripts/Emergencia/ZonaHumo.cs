using UnityEngine;

// Bolsa de humo. Mientras está activa, quita vida al jugador que está dentro:
// de pie recibe el daño completo y agachado mucho menos (lo calcula SaludJugador).
[RequireComponent(typeof(BoxCollider))]
public class ZonaHumo : MonoBehaviour
{
    [SerializeField] float danoPorSegundo = 8f;
    [SerializeField] ParticleSystem particulas;
    [SerializeField] bool activaAlInicio;
    [SerializeField] float segundosHastaDensidadMaxima = 6f;

    bool activa;
    bool contenida;
    float densidad;

    public bool Activa => activa;
    public bool Contenida => contenida;

    void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        if (activaAlInicio) Activar();
        else if (particulas != null) particulas.Stop();
    }

    public void Activar()
    {
        if (contenida || activa) return;
        activa = true;
        if (particulas != null) particulas.Play();
    }

    public void Desactivar()
    {
        activa = false;
        densidad = 0f;
        if (particulas != null) particulas.Stop();
    }

    // La puerta cortahumo deja esta zona libre de humo para siempre.
    public void Contener()
    {
        contenida = true;
        Desactivar();
    }

    void Update()
    {
        if (activa && densidad < 1f)
        {
            densidad = Mathf.MoveTowards(densidad, 1f, Time.deltaTime / Mathf.Max(0.1f, segundosHastaDensidadMaxima));
        }
    }

    void OnTriggerStay(Collider otro)
    {
        if (!activa) return;
        SaludJugador salud = otro.GetComponentInParent<SaludJugador>();
        if (salud != null) salud.RecibirDanoHumo(danoPorSegundo * Mathf.Max(0.3f, densidad));
    }
}
