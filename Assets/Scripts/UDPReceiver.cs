using UnityEngine;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System;
using System.Text;
using System.Globalization;

public class UDPReceiver : MonoBehaviour
{
    Thread receiveThread;
    UdpClient client;
    public int port = 8051;

    private float targetHeight = 0f;
    private float targetPitch = 0f;
    private bool hayPaqueteNuevo = false;
    private string ultimoResumen = "";

    [Tooltip("El valor Y del barco cuando esta tocando el agua en reposo")]
    public float offsetAltura = -1.0f;
    public float escalaAltura = 1f;
    public float escalaPitch = 1f;
    public float velocidadAvance = 10f;

    [Header("Orden de estados en el paquete BINARIO (Simulink Byte Pack)")]
    [Tooltip("Segun tu StateName: Altura, Velocidad_Z, Pitch, Velocidad_Pitch, Velocidad_Avance")]
    public int indiceAlturaBinario = 0;
    public int indicePitchBinario = 2;

    public Transform yateTransform;
    public bool freezePosition = false;
    public bool logDebug = true;

    void Start()
    {
        if (yateTransform != null)
        {
            Rigidbody rb = yateTransform.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.isKinematic = true;
                Debug.Log("UDPReceiver: Rigidbody puesto en modo kinematico.");
            }
        }
        else
        {
            Debug.LogWarning("UDPReceiver: 'yateTransform' NO esta asignado en el Inspector.");
        }

        InitUDP();
    }

    private void InitUDP()
    {
        print("Iniciando Receptor UDP para Simulink/MATLAB en puerto " + port);
        receiveThread = new Thread(new ThreadStart(ReceiveData));
        receiveThread.IsBackground = true;
        receiveThread.Start();
    }

    private void ReceiveData()
    {
        try
        {
            client = new UdpClient(port);
        }
        catch (Exception errBind)
        {
            Debug.LogError("UDPReceiver: NO se pudo abrir el puerto " + port + ". " + errBind.Message);
            return;
        }

        Debug.Log("UDPReceiver: escuchando correctamente en el puerto " + port + ". Esperando paquetes...");

        while (true)
        {
            try
            {
                IPEndPoint anyIP = new IPEndPoint(IPAddress.Any, 0);
                byte[] data = client.Receive(ref anyIP);

                if (TryParseComoTexto(data, out float altT, out float pitT, out string resumenT))
                {
                    targetHeight = altT;
                    targetPitch = pitT;
                    ultimoResumen = "[TEXTO] " + resumenT;
                    hayPaqueteNuevo = true;
                }
                else if (TryParseComoBinario(data, out float altB, out float pitB, out string resumenB))
                {
                    targetHeight = altB;
                    targetPitch = pitB;
                    ultimoResumen = "[BINARIO] " + resumenB;
                    hayPaqueteNuevo = true;
                }
                else
                {
                    Debug.LogWarning($"UDPReceiver: paquete de {data.Length} bytes no reconocido (ni texto CSV ni multiplo de 8 doubles).");
                }
            }
            catch (Exception err)
            {
                print(err.ToString());
            }
        }
    }

    // Intenta interpretar el paquete como "altura,pitch" en ASCII (formato de PRUEBA01.m)
    bool TryParseComoTexto(byte[] data, out float altura, out float pitch, out string resumen)
    {
        altura = 0; pitch = 0; resumen = "";
        try
        {
            string texto = Encoding.ASCII.GetString(data).Trim();
            string[] partes = texto.Split(',');
            if (partes.Length < 2) return false;

            if (float.TryParse(partes[0], NumberStyles.Float, CultureInfo.InvariantCulture, out altura) &&
                float.TryParse(partes[1], NumberStyles.Float, CultureInfo.InvariantCulture, out pitch))
            {
                resumen = texto;
                return true;
            }
        }
        catch { }
        return false;
    }

    // Intenta interpretar el paquete como N doubles binarias (formato del Byte Pack de Simulink)
    bool TryParseComoBinario(byte[] data, out float altura, out float pitch, out string resumen)
    {
        altura = 0; pitch = 0; resumen = "";
        if (data.Length < 8 || data.Length % 8 != 0) return false;

        int n = data.Length / 8;
        double[] valores = new double[n];
        for (int i = 0; i < n; i++)
        {
            valores[i] = BitConverter.ToDouble(data, i * 8);
        }

        int iAlt = Mathf.Clamp(indiceAlturaBinario, 0, n - 1);
        int iPitch = Mathf.Clamp(indicePitchBinario, 0, n - 1);

        altura = (float)valores[iAlt];
        pitch = (float)valores[iPitch];
        resumen = "[" + string.Join(", ", Array.ConvertAll(valores, v => v.ToString("F4"))) + "]";
        return true;
    }

    void Update()
    {
        if (hayPaqueteNuevo && logDebug)
        {
            Debug.Log($"{ultimoResumen} -> targetHeight={targetHeight:F4} targetPitch={targetPitch:F4}");
            hayPaqueteNuevo = false;
        }

        if (yateTransform == null) return;

        if (!freezePosition)
        {
            yateTransform.Translate(Vector3.right * velocidadAvance * Time.deltaTime);
        }

        Vector3 newPosition = yateTransform.position;
        newPosition.y = (targetHeight * escalaAltura) + offsetAltura;

        if (freezePosition)
        {
            newPosition.x = 0;
            newPosition.z = 0;
        }

        yateTransform.position = newPosition;

        Vector3 currentRotation = yateTransform.eulerAngles;
        currentRotation.x = (targetPitch * escalaPitch) * Mathf.Rad2Deg;
        yateTransform.eulerAngles = currentRotation;
    }

    void OnApplicationQuit()
    {
        if (receiveThread != null) receiveThread.Abort();
        if (client != null) client.Close();
    }
}