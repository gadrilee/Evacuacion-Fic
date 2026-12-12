using UnityEngine;
using UnityEngine.InputSystem;

// Mueve al jugador en primera persona con CharacterController e Input Actions.
// Permite agacharse (C o Ctrl izquierdo) para respirar menos humo.
// Permite saltar con Espacio para pasar mesas/escritorios o liberarse si queda encerrado.
[RequireComponent(typeof(CharacterController))]
public class ControladorPrimeraPersona : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] Transform camara;
    [SerializeField] InputActionReference accionMover;
    [SerializeField] InputActionReference accionMirar;
    [SerializeField] InputActionReference accionCorrer;
    [SerializeField] InputActionReference accionAgacharse;

    [Header("Velocidades (m/s)")]
    [SerializeField] float velocidadCaminar = 3.2f;
    [SerializeField] float velocidadCorrer = 5.4f;
    [SerializeField] float velocidadAgachado = 1.6f;
    [SerializeField] float gravedad = -20f;

    [Header("Salto")]
    [SerializeField] float alturaSalto = 1.55f;      // supera mesas y escritorios de 0.75-0.90 m
    [SerializeField] float coyoteTime = 0.12f;        // margen para saltar justo después de dejar el suelo

    [Header("Mirada")]
    [SerializeField] float sensibilidad = 0.12f;
    [SerializeField] float limiteVertical = 85f;

    [Header("Agacharse")]
    [SerializeField] float alturaAgachado = 1.0f;
    [SerializeField] float velocidadTransicion = 8f;

    CharacterController controlador;
    float velocidadVertical;
    float giroVertical;

    float alturaDePie;
    float baseCapsula;      // altura de los pies respecto al pivote
    float alturaCamaraDePie;
    bool quiereAgacharse;
    float tiempoDesdeSuelo;

    // Lo consultan SaludJugador, ZonaHumo y el HUD.
    public bool EstaAgachado { get; private set; }

    void Awake()
    {
        controlador = GetComponent<CharacterController>();
        alturaDePie = controlador.height;
        baseCapsula = controlador.center.y - controlador.height / 2f;
        if (camara != null) alturaCamaraDePie = camara.localPosition.y;
    }

    void OnEnable()
    {
        Habilitar(accionMover);
        Habilitar(accionMirar);
        Habilitar(accionCorrer);
        Habilitar(accionAgacharse);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    static void Habilitar(InputActionReference referencia)
    {
        if (referencia != null) referencia.action.Enable();
    }

    void Update()
    {
        Mirar();
        Agacharse();
        Mover();
    }

    void Mirar()
    {
        Vector2 raton = accionMirar != null
            ? accionMirar.action.ReadValue<Vector2>()
            : (Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero);
        raton *= sensibilidad;

        // El cuerpo gira a los lados y solo la cámara mira arriba y abajo.
        transform.Rotate(0f, raton.x, 0f);
        giroVertical = Mathf.Clamp(giroVertical - raton.y, -limiteVertical, limiteVertical);
        camara.localRotation = Quaternion.Euler(giroVertical, 0f, 0f);
    }

    void Agacharse()
    {
        bool pulsoC = accionAgacharse != null
            ? accionAgacharse.action.WasPressedThisFrame()
            : Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame;
        bool pulsoCtrl = Keyboard.current != null && Keyboard.current.leftCtrlKey.wasPressedThisFrame;

        // C y Ctrl alternan entre agachado y de pie.
        if (pulsoC || pulsoCtrl) quiereAgacharse = !quiereAgacharse;

        // Solo se levanta si no hay techo u objeto encima.
        bool agachar = quiereAgacharse || (EstaAgachado && !HayEspacioParaPararse());
        EstaAgachado = agachar;

        float alturaObjetivo = agachar ? alturaAgachado : alturaDePie;
        float altura = Mathf.MoveTowards(controlador.height, alturaObjetivo, velocidadTransicion * Time.deltaTime);
        controlador.height = altura;
        controlador.center = new Vector3(controlador.center.x, baseCapsula + altura / 2f, controlador.center.z);

        // La cámara baja lo mismo que baja la cápsula.
        if (camara != null)
        {
            Vector3 pos = camara.localPosition;
            pos.y = alturaCamaraDePie - (alturaDePie - altura);
            camara.localPosition = pos;
        }
    }

    bool HayEspacioParaPararse()
    {
        float radio = controlador.radius * 0.9f;
        Vector3 origen = transform.position + Vector3.up * (baseCapsula + controlador.height - controlador.radius);
        float distancia = alturaDePie - controlador.height + 0.05f;
        return !Physics.SphereCast(origen, radio, Vector3.up, out _, distancia, ~0, QueryTriggerInteraction.Ignore);
    }

    void Mover()
    {
        Vector2 entrada = accionMover != null ? accionMover.action.ReadValue<Vector2>() : LeerTeclado();
        bool corre = accionCorrer != null
            ? accionCorrer.action.IsPressed()
            : Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;

        float velocidad = EstaAgachado ? velocidadAgachado : (corre ? velocidadCorrer : velocidadCaminar);

        // Convierte la tecla pulsada en una dirección según hacia dónde mira el jugador.
        Vector3 direccion = transform.right * entrada.x + transform.forward * entrada.y;
        Vector3 movimiento = Vector3.ClampMagnitude(direccion, 1f) * velocidad;

        // La gravedad acumula velocidad hacia abajo mientras el jugador no toca el suelo.
        if (controlador.isGrounded && velocidadVertical < 0f)
        {
            velocidadVertical = -2f;
        }

        // Salto con Espacio (con un pequeño margen tras dejar el suelo).
        tiempoDesdeSuelo = controlador.isGrounded ? 0f : tiempoDesdeSuelo + Time.deltaTime;
        bool pulsoSalto = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
        if (pulsoSalto && tiempoDesdeSuelo <= coyoteTime && velocidadVertical <= 0.5f)
        {
            // Si estaba agachado intenta levantarse para no quedar trabado bajo un objeto.
            if (EstaAgachado && HayEspacioParaPararse()) quiereAgacharse = false;
            velocidadVertical = Mathf.Sqrt(2f * Mathf.Abs(gravedad) * alturaSalto);
            tiempoDesdeSuelo = coyoteTime + 1f;   // evita un segundo salto en el aire
        }
        velocidadVertical += gravedad * Time.deltaTime;
        movimiento.y = velocidadVertical;

        controlador.Move(movimiento * Time.deltaTime);
    }

    static Vector2 LeerTeclado()
    {
        Keyboard k = Keyboard.current;
        if (k == null) return Vector2.zero;
        float x = (k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f);
        float y = (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f);
        return new Vector2(x, y);
    }

    // CharacterController impide mover al jugador directamente: se apaga, se mueve y se enciende.
    public void Teletransportar(Vector3 posicion)
    {
        controlador.enabled = false;
        transform.position = posicion;
        controlador.enabled = true;
        velocidadVertical = 0f;
        tiempoDesdeSuelo = 0f;
    }
}
