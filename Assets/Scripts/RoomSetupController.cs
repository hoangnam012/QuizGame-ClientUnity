using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class RoomController : MonoBehaviour
{
    [Header("UI References")]
    public TMP_InputField roomCodeInput;

    [Header("Selections")]
    public string selectedSubject = ""; // Lưu chuyên đề Toán đang chọn

    [Header("Hiệu ứng chọn thẻ chuyên đề")]
    public Button[] subjectCards;
    public float selectedScale = 1.07f;
    public float unselectedScale = 0.97f;
    public Color dimmedCardColor = new Color(0.55f, 0.55f, 0.55f, 1f);

    private readonly List<Button> _cards = new List<Button>();
    private readonly List<Vector3> _baseScales = new List<Vector3>();
    private readonly List<Vector3> _targetScales = new List<Vector3>();
    private int _selectedCardIndex = -1;
    private bool isRoomCreated = false;

    private void Start()
    {
        InitializeSubjectCards();
    }

    private void InitializeSubjectCards()
    {
        _cards.Clear();
        _baseScales.Clear();
        _targetScales.Clear();

        if (subjectCards != null && subjectCards.Length > 0)
        {
            foreach (Button btn in subjectCards)
            {
                if (btn != null) RegisterCard(btn);
            }
        }
        else
        {
            Outline[] outlines = FindObjectsByType<Outline>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (Outline outline in outlines)
            {
                Button btn = outline.GetComponent<Button>();
                if (btn != null)
                {
                    RegisterCard(btn);
                }
            }
        }
    }

    private void RegisterCard(Button btn)
    {
        int idx = _cards.Count;
        _cards.Add(btn);
        Vector3 baseScale = btn.transform.localScale;
        _baseScales.Add(baseScale);
        _targetScales.Add(baseScale);

        Outline outline = btn.GetComponent<Outline>();
        if (outline != null) outline.enabled = false;

        Image img = btn.GetComponent<Image>();
        if (img != null) img.color = Color.white;

        btn.onClick.AddListener(() => HighlightSelectedCard(idx));
    }

    // Hàm này dùng để gắn vào sự kiện OnClick của 6 nút chuyên đề Toán
    public void SelectSubject(string subjectName)
    {
        selectedSubject = subjectName;
        Debug.Log("Đã chọn chuyên đề Toán: " + selectedSubject);

        if (_selectedCardIndex < 0 && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
        {
            Button clickedBtn = EventSystem.current.currentSelectedGameObject.GetComponent<Button>();
            int idx = _cards.IndexOf(clickedBtn);
            if (idx >= 0) HighlightSelectedCard(idx);
        }
    }

    private void HighlightSelectedCard(int selectedIndex)
    {
        _selectedCardIndex = selectedIndex;

        for (int i = 0; i < _cards.Count; i++)
        {
            Button btn = _cards[i];
            if (btn == null) continue;

            bool isSelected = i == selectedIndex;

            Outline outline = btn.GetComponent<Outline>();
            if (outline != null) outline.enabled = isSelected;

            Image img = btn.GetComponent<Image>();
            if (img != null) img.color = isSelected ? Color.white : dimmedCardColor;

            _targetScales[i] = _baseScales[i] * (isSelected ? selectedScale : unselectedScale);
        }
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
        for (int i = 0; i < _cards.Count; i++)
        {
            if (_cards[i] != null)
            {
                _cards[i].transform.localScale = Vector3.Lerp(
                    _cards[i].transform.localScale,
                    _targetScales[i],
                    Time.deltaTime * 12f);
            }
        }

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