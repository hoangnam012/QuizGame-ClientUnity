using System;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

public class NetworkManager : MonoBehaviour
{
    public static NetworkManager Instance;

    public string CurrentUsername { get; set; }
    public string CurrentRoomPin { get; set; }
    public int TeacherId { get; set; }
    public string TeacherUsername { get; set; }
    public int TeacherAvatarIndex { get; set; }
    public Sprite TeacherAvatarSprite { get; set; }
    public bool IsConnected => _isConnected;

    private TcpClient _client;
    private NetworkStream _stream;
    private CancellationTokenSource _cancelToken;
    private bool _isConnected = false;

    public event Action<string> OnMessageReceived;

    public static NetworkManager EnsureInstance()
    {
        if (Instance != null) return Instance;
        GameObject go = new GameObject("NetworkManager");
        return go.AddComponent<NetworkManager>();
    }

    private void Awake()
    {
        Application.runInBackground = true;
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public async Task<bool> ConnectToServerAsync(string ip, int port)
    {
        if (_isConnected) return true;

        try
        {
            _client = new TcpClient();
            await _client.ConnectAsync(ip, port);
            _stream = _client.GetStream();
            _isConnected = true;
            _cancelToken = new CancellationTokenSource();

            Debug.Log($"[TCP] Đã kết nối tới Server {ip}:{port}");
            _ = Task.Run(() => ListenForMessages(_cancelToken.Token));
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[TCP] Lỗi kết nối tới {ip}:{port} - {e.Message}");
            return false;
        }
    }

    public async void ConnectToServer(string ip, int port)
    {
        await ConnectToServerAsync(ip, port);
    }

    public void SendPacket(string message)
    {
        if (!_isConnected || _stream == null) return;

        try
        {
            if (!message.EndsWith("\n")) message += "\n";

            byte[] data = Encoding.UTF8.GetBytes(message);
            _stream.Write(data, 0, data.Length);
        }
        catch (Exception e)
        {
            Debug.LogError($"[TCP] Lỗi gửi tin: {e.Message}");
        }
    }

    private async Task ListenForMessages(CancellationToken token)
    {
        byte[] buffer = new byte[4096];

        while (_isConnected && !token.IsCancellationRequested)
        {
            try
            {
                int bytes = await _stream.ReadAsync(buffer, 0, buffer.Length, token);
                if (bytes > 0)
                {
                    string incomingData = Encoding.UTF8.GetString(buffer, 0, bytes);

                    string[] packets = incomingData.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);

                    foreach (string packet in packets)
                    {
                        string cleanPacket = packet.Replace("\0", string.Empty).Trim();

                        if (!string.IsNullOrEmpty(cleanPacket))
                        {
                            Debug.Log($"[TCP CORE NHẬN] {cleanPacket}");
                            OnMessageReceived?.Invoke(cleanPacket);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[TCP Lỗi Ngầm] {ex.Message}");
                Disconnect();
            }
        }
    }

    public void LogoutTeacher()
    {
        if (_isConnected && !string.IsNullOrEmpty(CurrentRoomPin))
        {
            string uname = !string.IsNullOrEmpty(TeacherUsername) ? TeacherUsername : CurrentUsername;
            SendPacket($"LEAVE_ROOM:{CurrentRoomPin}:{uname}");
        }

        TeacherId = 0;
        TeacherUsername = string.Empty;
        TeacherAvatarIndex = 0;
        TeacherAvatarSprite = null;
        CurrentUsername = string.Empty;
        CurrentRoomPin = string.Empty;

        PlayerPrefs.DeleteKey("TeacherId");
        PlayerPrefs.DeleteKey("TeacherUsername");
        PlayerPrefs.DeleteKey("TeacherAvatarIndex");
        PlayerPrefs.DeleteKey("CurrentRoomPIN");
        PlayerPrefs.DeleteKey("Username");
        PlayerPrefs.Save();

        Disconnect();
    }

    public void Disconnect()
    {
        if (!_isConnected) return;
        _isConnected = false;
        _cancelToken?.Cancel();
        _stream?.Close();
        _client?.Close();
    }
    private void OnApplicationQuit()
    {
        Debug.Log("[TCP] Đang chủ động cúp máy trước khi thoát...");
        Disconnect();
    }

    private void OnDestroy()
    {
        Disconnect();
    }
}