using UnityEngine;

// Tipos de personas rescatables y su puntaje en el simulacro.
public enum TipoPersonaje { Estudiante, AuxiliarLaboratorio, Limpieza, Docente, Decano }

public static class PuntajePersonaje
{
    public static readonly TipoPersonaje[] OrdenPorPuntaje =
        { TipoPersonaje.Decano, TipoPersonaje.Docente, TipoPersonaje.AuxiliarLaboratorio, TipoPersonaje.Limpieza, TipoPersonaje.Estudiante };

    public static int Puntos(TipoPersonaje t)
    {
        switch (t)
        {
            case TipoPersonaje.Decano: return 500;
            case TipoPersonaje.Docente: return 250;
            case TipoPersonaje.AuxiliarLaboratorio: return 150;
            case TipoPersonaje.Limpieza: return 150;
            default: return 100;
        }
    }

    public static string Plural(TipoPersonaje t)
    {
        switch (t)
        {
            case TipoPersonaje.Decano: return "Decano Miguel Peinado";
            case TipoPersonaje.Docente: return "Docentes";
            case TipoPersonaje.AuxiliarLaboratorio: return "Auxiliares de Lab.";
            case TipoPersonaje.Limpieza: return "Personal de Limpieza";
            default: return "Estudiantes";
        }
    }

    public static string ColorHex(TipoPersonaje t) => t == TipoPersonaje.Decano ? "#FFD700" : "#FFB347";
}
