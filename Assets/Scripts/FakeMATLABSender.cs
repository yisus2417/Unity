using UnityEngine;
using System;
using System.Net.Sockets;

public class FakeMATLABSender : MonoBehaviour
{
    private UdpClient client;
    public int port = 8051;
    public string ip = "127.0.0.1"; // Localhost (tu misma PC)

    void Start()
    {
        client = new UdpClient();
        Debug.Log("Falso MATLAB iniciado. Transmitiendo en puerto " + port);
    }

    void Update()
    {
        // 1. Crear el comportamiento simulado (Olas suaves)
        float tiempo = Time.time;
        
        // La altura oscila suavemente entre -0.2 y 0.2 metros cerca del nivel del agua
        double fakeHeight = 0.0 + (Math.Sin(tiempo) * 0.2); 

        // El pitch oscila apenas unos 2.8 grados (0.05 radianes)
        double fakePitch = Math.Cos(tiempo * 1.5) * 0.05;

        // 2. Convertir los números a Bytes (Formato Simulink de 64 bits / Double)
        byte[] heightBytes = BitConverter.GetBytes(fakeHeight);
        byte[] pitchBytes = BitConverter.GetBytes(fakePitch);

        // 3. Empaquetar todo en un solo mensaje de 16 bytes
        byte[] data = new byte[16];
        Buffer.BlockCopy(heightBytes, 0, data, 0, 8);
        Buffer.BlockCopy(pitchBytes, 0, data, 8, 8);

        // 4. Enviar a tu UDPReceiver
        try 
        {
            client.Send(data, data.Length, ip, port);
        } 
        catch (Exception e) 
        {
            Debug.LogError("Error al enviar desde el falso MATLAB: " + e.Message);
        }
    }

    void OnApplicationQuit()
    {
        if(client != null) client.Close();
    }
}