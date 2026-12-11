using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// Bloquea una ruta (escombros, fuego y humo) un tiempo después de iniciar la emergencia.
// Activa un NavMeshObstacle con carving para que los NPC recalculen su camino.
public class BloqueoRuta : MonoBehaviour
{
    [SerializeField] string nombreRuta = "Salida de emergencia sur";
    [SerializeField] float segundosTrasEmergencia = 35f;
    [SerializeField] GameObject[] objetosBloqueo;
    [SerializeField] NavMeshObstacle obstaculo;
    [SerializeField] Fuego[] fuegosBloqueo;
    [SerializeField] SenalSalida[] senalesAfectadas;
    [SerializeField] Transform salidaBloqueada;   // punto de salida que deja de servir

    // Los NPC se suscriben para cambiar de salida.
    public static event Action<BloqueoRuta> AlBloquearRuta;

    public bool Bloqueada { get; private set; }
    public Transform SalidaBloqueada => salidaBloqueada;

    void Awake()
    {
        foreach (GameObject o in objetosBloqueo) if (o != null) o.SetActive(false);
        if (obstaculo != null)
        {
            obstaculo.carving = true;
            obstaculo.carveOnlyStationary = false;
            obstaculo.enabled = false;
        }
    }

    void Start()
    {
        if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.AlCambiarEstado += AlCambiarEstado;
    }

    void OnDestroy()
    {
        if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.AlCambiarEstado -= AlCambiarEstado;
    }

    void AlCambiarEstado(EstadoSimulacro estado)
    {
        if (estado == EstadoSimulacro.Emergencia) StartCoroutine(EsperarYBloquear());
    }

    IEnumerator EsperarYBloquear()
    {
        yield return new WaitForSeconds(segundosTrasEmergencia);
        Bloquear();
    }

    public void Bloquear()
    {
        if (Bloqueada) return;
        Bloqueada = true;
        foreach (GameObject o in objetosBloqueo) if (o != null) o.SetActive(true);
        if (obstaculo != null) obstaculo.enabled = true;
        foreach (Fuego f in fuegosBloqueo) if (f != null) f.Encender();
        foreach (SenalSalida s in senalesAfectadas) if (s != null) s.SetEstado(EstadoSenal.Bloqueada);

        Debug.Log("Ruta bloqueada: " + nombreRuta);
        if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.Avisar("¡Derrumbe! " + nombreRuta + " BLOQUEADA. Usa otra salida.");
        AlBloquearRuta?.Invoke(this);
    }
}
