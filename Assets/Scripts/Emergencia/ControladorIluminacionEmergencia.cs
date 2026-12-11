using System.Collections;
using UnityEngine;

// Al empezar la emergencia corta la luz normal (con un parpadeo), enciende las luces
// de emergencia, activa LucesAlarma, suena la alarma y pone las señales en modo emergencia.
public class ControladorIluminacionEmergencia : MonoBehaviour
{
    [SerializeField] Light[] lucesNormales;
    [SerializeField] Renderer[] lamparasNormales;
    [SerializeField] Material materialLamparaApagada;
    [SerializeField] Light[] lucesEmergencia;
    [SerializeField] LucesAlarma lucesAlarma;
    [SerializeField] AudioSource[] sirenas;
    [SerializeField] SenalSalida[] senales;
    [SerializeField] int parpadeos = 3;

    void Awake()
    {
        foreach (Light l in lucesEmergencia) if (l != null) l.enabled = false;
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
        if (estado == EstadoSimulacro.Emergencia) ActivarEmergencia();
        else if (estado != EstadoSimulacro.Normal) foreach (AudioSource s in sirenas) if (s != null) s.volume *= 0.3f;
    }

    public void ActivarEmergencia()
    {
        StartCoroutine(CorteDeLuz());
        if (lucesAlarma != null) lucesAlarma.Activar();
        foreach (AudioSource s in sirenas) if (s != null) { s.loop = true; s.Play(); }
        foreach (SenalSalida s in senales) if (s != null) s.SetEstado(EstadoSenal.Emergencia);
    }

    IEnumerator CorteDeLuz()
    {
        // Parpadeo antes del corte, como cuando salta la energía.
        for (int i = 0; i < parpadeos; i++)
        {
            CambiarLucesNormales(false);
            yield return new WaitForSeconds(0.12f);
            CambiarLucesNormales(true);
            yield return new WaitForSeconds(0.18f);
        }
        CambiarLucesNormales(false);
        if (materialLamparaApagada != null)
            foreach (Renderer r in lamparasNormales) if (r != null) r.sharedMaterial = materialLamparaApagada;
        foreach (Light l in lucesEmergencia) if (l != null) l.enabled = true;
    }

    void CambiarLucesNormales(bool encendidas)
    {
        foreach (Light l in lucesNormales) if (l != null) l.enabled = encendidas;
    }
}
