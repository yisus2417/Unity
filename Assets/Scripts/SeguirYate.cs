using UnityEngine;

public class SeguirYate : MonoBehaviour
{
    [Header("Objetivo a seguir")]
    public Transform objetivo; 

    [Header("Posición relativa de la cámara")]
    [Tooltip("X: izquierda/derecha, Y: altura, Z: adelante/atrás")]
    public Vector3 offset = new Vector3(-20f, 8f, 0f); 

    [Header("Configuración")]
    public float suavidadMovimiento = 5f;
    public float suavidadRotacion = 5f;

    void LateUpdate()
    {
        if (objetivo == null) return;

        // 1. Calcular a dónde debería ir la cámara
        Vector3 posicionDeseada = objetivo.position + objetivo.TransformDirection(offset);
        
        // 2. Mover la cámara suavemente hacia esa posición
        transform.position = Vector3.Lerp(transform.position, posicionDeseada, Time.deltaTime * suavidadMovimiento);

        // 3. Hacer que la cámara siempre mire hacia el barco
        Quaternion rotacionDeseada = Quaternion.LookRotation(objetivo.position - transform.position);
        transform.rotation = Quaternion.Slerp(transform.rotation, rotacionDeseada, Time.deltaTime * suavidadRotacion);
    }
}
