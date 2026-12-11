using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Propaga el incendio con corrutinas: enciende los focos iniciales al empezar la emergencia,
// después activa nuevas etapas (fuego y humo en otras zonas) y hace crecer los fuegos encendidos.
public class PropagadorIncendio : MonoBehaviour
{
    [Serializable]
    public class EtapaPropagacion
    {
        public string nombre = "Etapa";
        public float segundosDesdeEmergencia = 20f;
        public Fuego[] fuegosNuevos;
        public ZonaHumo[] humosNuevos;
    }

    [SerializeField] Fuego[] fuegosIniciales;
    [SerializeField] ZonaHumo[] humosIniciales;
    [SerializeField] EtapaPropagacion[] etapas;
    [SerializeField] float intervaloCrecimiento = 12f;
    [SerializeField] float factorCrecimiento = 1.12f;
    [SerializeField] float escalaMaxima = 2f;

    readonly List<Fuego> activos = new List<Fuego>();
    bool iniciado;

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
        if (estado == EstadoSimulacro.Emergencia) IniciarPropagacion();
        else if (estado != EstadoSimulacro.Normal) StopAllCoroutines();
    }

    public void IniciarPropagacion()
    {
        if (iniciado) return;
        iniciado = true;
        Activar(fuegosIniciales, humosIniciales);
        StartCoroutine(RecorrerEtapas());
        StartCoroutine(CrecerFuegos());
    }

    void Activar(Fuego[] fuegos, ZonaHumo[] humos)
    {
        if (fuegos != null)
            foreach (Fuego f in fuegos) if (f != null) { f.Encender(); activos.Add(f); }
        if (humos != null)
            foreach (ZonaHumo h in humos) if (h != null) h.Activar();
    }

    IEnumerator RecorrerEtapas()
    {
        float transcurrido = 0f;
        foreach (EtapaPropagacion etapa in etapas)
        {
            float espera = Mathf.Max(0f, etapa.segundosDesdeEmergencia - transcurrido);
            yield return new WaitForSeconds(espera);
            transcurrido = etapa.segundosDesdeEmergencia;
            Activar(etapa.fuegosNuevos, etapa.humosNuevos);
            if (GestorSimulacro.Instancia != null) GestorSimulacro.Instancia.Avisar("El fuego se propaga: " + etapa.nombre);
        }
    }

    IEnumerator CrecerFuegos()
    {
        var espera = new WaitForSeconds(intervaloCrecimiento);
        while (true)
        {
            yield return espera;
            foreach (Fuego f in activos) if (f != null && f.EstaEncendido) f.Crecer(factorCrecimiento, escalaMaxima);
        }
    }
}
