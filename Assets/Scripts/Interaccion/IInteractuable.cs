using UnityEngine;

// Contrato para todo objeto con el que el jugador puede interactuar con la tecla E.
public interface IInteractuable
{
    // Texto que se muestra en el HUD, por ejemplo "Recoger extintor".
    string TextoInteraccion { get; }

    // Falso cuando el objeto ya no acepta interacción (ya usado, ya rescatado...).
    bool PuedeInteractuar { get; }

    // Lo llama InteraccionJugador cuando el jugador pulsa E mirando al objeto.
    void Interactuar(GameObject jugador);
}
