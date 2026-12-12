using System.Collections.Generic;
using UnityEngine;

// Punto de encuentro en la cancha de fútbol. Cuando el jugador entra durante la emergencia
// termina la evacuación. Las personas rescatadas usan Contiene() para saber si llegaron.
[RequireComponent(typeof(BoxCollider))]
public class ZonaSegura : MonoBehaviour
{
    static readonly List<ZonaSegura> zonas = new List<ZonaSegura>();
    BoxCollider caja;

    void Awake()
    {
        caja = GetComponent<BoxCollider>();
        caja.isTrigger = true;
    }

    void OnEnable() { zonas.Add(this); }
    void OnDisable() { zonas.Remove(this); }

    public static bool Contiene(Vector3 punto)
    {
        foreach (ZonaSegura z in zonas)
        {
            Bounds b = z.caja.bounds;
            b.Expand(new Vector3(0f, 4f, 0f));
            if (b.Contains(punto)) return true;
        }
        return false;
    }

    void OnTriggerEnter(Collider otro)
    {
        if (otro.GetComponentInParent<ControladorPrimeraPersona>() != null && GestorSimulacro.Instancia != null)
        {
            GestorSimulacro.Instancia.JugadorEntroZonaSegura();
        }
    }

    void OnTriggerExit(Collider otro)
    {
        if (otro.GetComponentInParent<ControladorPrimeraPersona>() != null && GestorSimulacro.Instancia != null)
        {
            GestorSimulacro.Instancia.JugadorSalioZonaSegura();
        }
    }
}
