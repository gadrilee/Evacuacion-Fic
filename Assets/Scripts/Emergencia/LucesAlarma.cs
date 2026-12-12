using UnityEngine;
using UnityEngine.Rendering;

// Luces rojas que laten durante la emergencia y bajan el sol y el cielo.
public class LucesAlarma : MonoBehaviour
{
    [SerializeField] Light[] luces;
    [SerializeField] Light sol;
    [SerializeField] float intensidadMaxima = 4f;
    [SerializeField] float velocidad = 2f;
    [SerializeField] float intendidadSolEmergencia = 0.4f;
    [SerializeField] float intensidadCieloEmergencia = 0.3f;

    bool activas;

    void Awake()
    {
        foreach (Light luz in luces)
        {
            if (luz != null) luz.enabled = false;
        }
    }

    public void Activar()
    {
        activas = true;
        if (sol != null) sol.intensity = intendidadSolEmergencia;

        if (RenderSettings.ambientMode == AmbientMode.Skybox) RenderSettings.ambientIntensity = intensidadCieloEmergencia;
        else
        {
            // Ambiente tricolor (escenario luminoso de día): se atenúa igual para el apagón.
            RenderSettings.ambientSkyColor *= intensidadCieloEmergencia;
            RenderSettings.ambientEquatorColor *= intensidadCieloEmergencia;
            RenderSettings.ambientGroundColor *= intensidadCieloEmergencia;
        }
        DynamicGI.UpdateEnvironment();

        foreach (Light luz in luces)
        {
            if (luz != null) luz.enabled = true;
        }
    }

    void Update()
    {
        if (!activas)
        {
            return;
        }

        float latido = Mathf.PingPong(Time.time * velocidad, 1f);
        foreach (Light luz in luces)
        {
            if (luz != null) luz.intensity = latido * intensidadMaxima;
        }
    }
}
