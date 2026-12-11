using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

public class RoomController : MonoBehaviour
{
    [Header("UI References")]
    public TMP_InputField roomCodeInput;

    [Header("Selections")]
    public string selectedSubject = ""; // Lưu chuyên đề Toán đang chọn

    private bool isRoomCreated = false;

    // Hàm này dùng để gắn vào sự kiện OnClick của 6 nút chuyên đề Toán
    public void SelectSubject(string subjectName)
    {
        selectedSubject = subjectName;
        Debug.Log("Đã chọn chuyên đề Toán: " + selectedSubject);
    }

    public void OnBtnCreateRoomClicked()
    {
        string roomCode = roomCodeInput != null ? roomCodeInput.text.Trim() : "";

        if (string.IsNullOrEmpty(roomCode))
        {
            Debug.LogWarning("Ê, chưa nhập mã code phòng kìa!");
            return;
        }

        if (string.IsNullOrEmpty(selectedSubject))
        {
            Debug.LogWarning("Vui lòng chọn 1 chuyên đề Toán trước khi tạo phòng!");
            return;
        }

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnMessageReceived -= HandleServerResponse;
            NetworkManager.Instance.OnMessageReceived += HandleServerResponse;

            // Gói tin gửi lên TCP Server: CREATE_ROOM:MãPhòng:ChuyênĐề
            string packet = $"CREATE_ROOM:{roomCode}:{selectedSubject}";
            NetworkManager.Instance.SendPacket(packet);
            Debug.Log($"[Gửi Server] {packet}");
        }
        else
        {
            Debug.LogError("NetworkManager.Instance is null!");
        }
    }

    public void OnBtnJoinRoomClicked()
    {
        string roomCode = roomCodeInput != null ? roomCodeInput.text.Trim() : "";
        if (string.IsNullOrEmpty(roomCode))
        {
            Debug.LogWarning("Chưa nhập mã phòng để vào kìa!");
            return;
        }

        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnMessageReceived -= HandleServerResponse;
            NetworkManager.Instance.OnMessageReceived += HandleServerResponse;

            string packet = $"JOIN_ROOM:{roomCode}";
            NetworkManager.Instance.SendPacket(packet);
            Debug.Log($"[Gửi Server] {packet}");
        }
    }

    private void HandleServerResponse(string message)
    {
        Debug.Log($"[RoomController Nhận] {message}");
        if (message.Contains("CREATE_SUCCESS") || message.Contains("JOIN_SUCCESS"))
        {
            Debug.Log("Vào phòng thành công, chuẩn bị chuyển Scene!");
            isRoomCreated = true;
        }
        else if (message.Contains("ROOM_EXISTS"))
        {
            Debug.LogWarning("Mã code này đã có người xài!");
            if (NetworkManager.Instance != null)
                NetworkManager.Instance.OnMessageReceived -= HandleServerResponse;
        }
        else if (message.Contains("ROOM_NOT_FOUND"))
        {
            Debug.LogWarning("Phòng không tồn tại, kiểm tra lại mã code!");
            if (NetworkManager.Instance != null)
                NetworkManager.Instance.OnMessageReceived -= HandleServerResponse;
        }
    }

    private void Update()
    {
        if (isRoomCreated)
        {
            isRoomCreated = false;
            if (NetworkManager.Instance != null)
                NetworkManager.Instance.OnMessageReceived -= HandleServerResponse;

            if (roomCodeInput != null)
            {
                string pin = roomCodeInput.text.Trim();
                PlayerPrefs.SetString("CurrentRoomPIN", pin);
                if (NetworkManager.Instance != null)
                {
                    NetworkManager.Instance.CurrentRoomPin = pin;
                }
            }

            SceneManager.LoadScene("MainScene");
        }
    }
}

public class RoomSetupController : RoomController
{
}