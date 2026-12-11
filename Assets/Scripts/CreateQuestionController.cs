using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class CreateQuestionController : MonoBehaviour
{
    [Serializable]
    private class QuestionDraft
    {
        public string content = string.Empty;
        public string optionA = string.Empty;
        public string optionB = string.Empty;
        public string optionC = string.Empty;
        public string optionD = string.Empty;
        public int correctOption = 1;
    }

    [Header("Bộ câu hỏi & Nội dung")]
    public TMP_InputField questionSetInput;
    public string defaultQuestionSetTitle = "BoCauHoi";
    public TMP_InputField questionInput;

    [Header("4 Ô nhập đáp án")]
    public TMP_InputField optionAInput;
    public TMP_InputField optionBInput;
    public TMP_InputField optionCInput;
    public TMP_InputField optionDInput;

    [Header("Chọn đáp án đúng (Toggle A/B/C/D)")]
    public Toggle toggleA;
    public Toggle toggleB;
    public Toggle toggleC;
    public Toggle toggleD;

    [Header("Điều hướng Câu trước / Câu sau & Tổng số")]
    public TMP_Text totalQuestionsText;
    public Button prevButton;
    public Button nextButton;

    [Header("Thiết lập thời gian mỗi câu (giây)")]
    public TMP_InputField timeInput;
    public TMP_Text timeText;
    public int questionTimeSeconds = 10;

    [Header("Tùy chọn UI phụ")]
    public TMP_Text teacherNameText;
    public TMP_Text statusText;
    public string loginSceneName = "SignUp";
    public string mainSceneName = "MainScene";

    [Header("Avatar Giáo viên (tùy chọn)")]
    public Sprite[] avatarOptions;
    public Image avatarPreviewImage;
    public GameObject avatarPickerPanel;

    private GameObject _generatedAvatarPopup;

    private readonly object _lock = new object();
    private readonly List<QuestionDraft> _drafts = new List<QuestionDraft>();
    private int _currentIndex = 0;

    private int _expectedSaves = 0;
    private int _completedSaves = 0;
    private bool _isSubmitting = false;
    private bool _waitingCreateRoom = false;
    private string _activeSetTitle;
    private string _pendingRoomCode;
    private bool _enterMainScene = false;
    private string _pendingError;
    private bool _subscribed;

    private void Start()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnMessageReceived += HandleServerMessage;
            _subscribed = true;
        }

        string teacherName = !string.IsNullOrEmpty(NetworkManager.Instance?.TeacherUsername)
            ? NetworkManager.Instance.TeacherUsername
            : PlayerPrefs.GetString("TeacherUsername", "Giáo viên");

        if (teacherNameText != null)
        {
            teacherNameText.text = teacherName;
        }

        _drafts.Clear();
        _drafts.Add(new QuestionDraft());
        _currentIndex = 0;
        LoadDraftToUI(_drafts[0]);
        RefreshNavigationUI();

        if (timeInput != null)
        {
            if (int.TryParse(timeInput.text.Trim(), out int initialSeconds))
            {
                questionTimeSeconds = Mathf.Clamp(initialSeconds, 5, 120);
            }
            else
            {
                timeInput.text = questionTimeSeconds.ToString();
            }

            timeInput.contentType = TMP_InputField.ContentType.IntegerNumber;
            timeInput.onEndEdit.AddListener(OnTimeInputEndEdit);
        }

        RefreshTimeUI();
        BindTopRightAvatarClick();
        RefreshTeacherAvatarPreview();
    }

    private void BindTopRightAvatarClick()
    {
        if (avatarPreviewImage == null)
        {
            GameObject userObj = GameObject.Find("UserObject");
            if (userObj != null)
            {
                avatarPreviewImage = userObj.transform.Find("Image")?.GetComponent<Image>();
            }
        }

        if (avatarPreviewImage == null) return;

        Button avatarBtn = avatarPreviewImage.GetComponent<Button>();
        if (avatarBtn == null)
        {
            avatarBtn = avatarPreviewImage.gameObject.AddComponent<Button>();
        }

        avatarBtn.onClick.RemoveListener(OnBtnOpenAvatarPickerClicked);
        avatarBtn.onClick.AddListener(OnBtnOpenAvatarPickerClicked);
    }

    public void OnBtnOpenAvatarPickerClicked()
    {
        if (avatarPickerPanel != null)
        {
            avatarPickerPanel.SetActive(!avatarPickerPanel.activeSelf);
            return;
        }

        if (_generatedAvatarPopup != null)
        {
            Destroy(_generatedAvatarPopup);
            _generatedAvatarPopup = null;
            return;
        }

        if (avatarOptions == null || avatarOptions.Length == 0)
        {
            SetStatus("Chưa có danh sách avatar trong Avatar Options.");
            return;
        }

        Canvas canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null) return;

        _generatedAvatarPopup = new GameObject("AvatarPickerPopup");
        _generatedAvatarPopup.transform.SetParent(canvas.transform, false);

        RectTransform popupRect = _generatedAvatarPopup.AddComponent<RectTransform>();
        popupRect.anchorMin = new Vector2(0.5f, 0.5f);
        popupRect.anchorMax = new Vector2(0.5f, 0.5f);
        popupRect.pivot = new Vector2(0.5f, 0.5f);
        popupRect.anchoredPosition = Vector2.zero;
        popupRect.sizeDelta = new Vector2(560f, 340f);

        Image bg = _generatedAvatarPopup.AddComponent<Image>();
        bg.color = new Color(0.1f, 0.12f, 0.18f, 0.96f);

        GameObject titleObj = new GameObject("Title");
        titleObj.transform.SetParent(_generatedAvatarPopup.transform, false);
        TMP_Text titleTmp = titleObj.AddComponent<TextMeshProUGUI>();
        titleTmp.text = "Chọn Avatar";
        titleTmp.fontSize = 26;
        titleTmp.fontStyle = FontStyles.Bold;
        titleTmp.alignment = TextAlignmentOptions.Center;
        titleTmp.color = Color.white;
        RectTransform titleRect = titleObj.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0.5f, 1f);
        titleRect.anchorMax = new Vector2(0.5f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(0f, -14f);
        titleRect.sizeDelta = new Vector2(400f, 40f);

        GameObject gridObj = new GameObject("AvatarGrid");
        gridObj.transform.SetParent(_generatedAvatarPopup.transform, false);
        RectTransform gridRect = gridObj.AddComponent<RectTransform>();
        gridRect.anchorMin = new Vector2(0.5f, 0.5f);
        gridRect.anchorMax = new Vector2(0.5f, 0.5f);
        gridRect.pivot = new Vector2(0.5f, 0.5f);
        gridRect.anchoredPosition = new Vector2(0f, -10f);
        gridRect.sizeDelta = new Vector2(500f, 210f);

        GridLayoutGroup grid = gridObj.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(88f, 88f);
        grid.spacing = new Vector2(14f, 14f);
        grid.childAlignment = TextAnchor.MiddleCenter;

        for (int i = 0; i < avatarOptions.Length; i++)
        {
            if (avatarOptions[i] == null) continue;
            int idx = i;

            GameObject itemObj = new GameObject($"Avatar_{idx}");
            itemObj.transform.SetParent(gridObj.transform, false);
            Image itemImg = itemObj.AddComponent<Image>();
            itemImg.sprite = avatarOptions[idx];
            itemImg.preserveAspect = true;

            Button itemBtn = itemObj.AddComponent<Button>();
            itemBtn.onClick.AddListener(() =>
            {
                SelectAvatar(idx);
                CloseAvatarPicker();
            });
        }

        GameObject closeObj = new GameObject("CloseButton");
        closeObj.transform.SetParent(_generatedAvatarPopup.transform, false);
        Image closeImg = closeObj.AddComponent<Image>();
        closeImg.color = new Color(0.75f, 0.22f, 0.22f, 1f);
        Button closeBtn = closeObj.AddComponent<Button>();
        closeBtn.onClick.AddListener(CloseAvatarPicker);

        RectTransform closeRect = closeObj.GetComponent<RectTransform>();
        closeRect.anchorMin = new Vector2(0.5f, 0f);
        closeRect.anchorMax = new Vector2(0.5f, 0f);
        closeRect.pivot = new Vector2(0.5f, 0f);
        closeRect.anchoredPosition = new Vector2(0f, 14f);
        closeRect.sizeDelta = new Vector2(130f, 38f);

        GameObject closeTxtObj = new GameObject("Text");
        closeTxtObj.transform.SetParent(closeObj.transform, false);
        TMP_Text closeTmp = closeTxtObj.AddComponent<TextMeshProUGUI>();
        closeTmp.text = "Đóng";
        closeTmp.fontSize = 18;
        closeTmp.fontStyle = FontStyles.Bold;
        closeTmp.alignment = TextAlignmentOptions.Center;
        closeTmp.color = Color.white;
        RectTransform closeTxtRect = closeTxtObj.GetComponent<RectTransform>();
        closeTxtRect.anchorMin = Vector2.zero;
        closeTxtRect.anchorMax = Vector2.one;
        closeTxtRect.offsetMin = Vector2.zero;
        closeTxtRect.offsetMax = Vector2.zero;
    }

    private void CloseAvatarPicker()
    {
        if (avatarPickerPanel != null)
        {
            avatarPickerPanel.SetActive(false);
        }

        if (_generatedAvatarPopup != null)
        {
            Destroy(_generatedAvatarPopup);
            _generatedAvatarPopup = null;
        }
    }

    public void SelectAvatar(int index)
    {
        if (avatarOptions == null || avatarOptions.Length == 0) return;
        int clamped = Mathf.Clamp(index, 0, avatarOptions.Length - 1);
        ApplyAndSaveTeacherAvatar(clamped);
    }

    public void OnBtnNextAvatarClicked()
    {
        if (avatarOptions == null || avatarOptions.Length == 0) return;
        int current = NetworkManager.Instance != null ? NetworkManager.Instance.TeacherAvatarIndex : PlayerPrefs.GetInt("TeacherAvatarIndex", 0);
        ApplyAndSaveTeacherAvatar((current + 1) % avatarOptions.Length);
    }

    public void OnBtnPrevAvatarClicked()
    {
        if (avatarOptions == null || avatarOptions.Length == 0) return;
        int current = NetworkManager.Instance != null ? NetworkManager.Instance.TeacherAvatarIndex : PlayerPrefs.GetInt("TeacherAvatarIndex", 0);
        ApplyAndSaveTeacherAvatar((current - 1 + avatarOptions.Length) % avatarOptions.Length);
    }

    private void ApplyAndSaveTeacherAvatar(int avatarIndex)
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.TeacherAvatarIndex = avatarIndex;
            if (avatarOptions != null && avatarIndex >= 0 && avatarIndex < avatarOptions.Length)
            {
                NetworkManager.Instance.TeacherAvatarSprite = avatarOptions[avatarIndex];
            }
            int teacherId = NetworkManager.Instance.TeacherId > 0 ? NetworkManager.Instance.TeacherId : PlayerPrefs.GetInt("TeacherId", 0);
            if (teacherId > 0 && NetworkManager.Instance.IsConnected)
            {
                NetworkManager.Instance.SendPacket($"TEACHER_SET_AVATAR:{teacherId}:{avatarIndex}");
            }
        }
        PlayerPrefs.SetInt("TeacherAvatarIndex", avatarIndex);
        PlayerPrefs.Save();
        RefreshTeacherAvatarPreview();
    }

    private void RefreshTeacherAvatarPreview()
    {
        if (avatarPreviewImage == null || avatarOptions == null || avatarOptions.Length == 0) return;
        int index = NetworkManager.Instance != null ? NetworkManager.Instance.TeacherAvatarIndex : PlayerPrefs.GetInt("TeacherAvatarIndex", 0);
        index = Mathf.Clamp(index, 0, avatarOptions.Length - 1);
        if (avatarOptions[index] != null)
        {
            avatarPreviewImage.sprite = avatarOptions[index];
            avatarPreviewImage.color = Color.white;
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.TeacherAvatarSprite = avatarOptions[index];
            }
        }
    }

    private void OnTimeInputEndEdit(string raw)
    {
        if (int.TryParse(raw.Trim(), out int parsed))
        {
            SetQuestionTime(parsed);
        }
        else
        {
            SetQuestionTime(questionTimeSeconds);
        }
    }

    public void OnBtnIncreaseTimeClicked()
    {
        SetQuestionTime(GetConfiguredTimeSeconds() + 5);
    }

    public void OnBtnDecreaseTimeClicked()
    {
        SetQuestionTime(GetConfiguredTimeSeconds() - 5);
    }

    public void SetQuestionTime(int seconds)
    {
        questionTimeSeconds = Mathf.Clamp(seconds, 5, 120);
        if (timeInput != null)
        {
            timeInput.text = questionTimeSeconds.ToString();
        }
        RefreshTimeUI();
    }

    private int GetConfiguredTimeSeconds()
    {
        if (timeInput != null && int.TryParse(timeInput.text.Trim(), out int parsed))
        {
            questionTimeSeconds = Mathf.Clamp(parsed, 5, 120);
        }
        else
        {
            questionTimeSeconds = Mathf.Clamp(questionTimeSeconds, 5, 120);
        }
        return questionTimeSeconds;
    }

    private void RefreshTimeUI()
    {
        if (timeText != null)
        {
            timeText.text = $"Thiết lập thời gian: {questionTimeSeconds}";
        }
    }

    public void OnBtnPrevQuestionClicked()
    {
        if (_isSubmitting) return;

        SaveUIToCurrentDraft();
        if (_currentIndex > 0)
        {
            _currentIndex--;
            LoadDraftToUI(_drafts[_currentIndex]);
            RefreshNavigationUI();
            SetStatus(string.Empty);
        }
    }

    public void OnBtnNextQuestionClicked()
    {
        if (_isSubmitting) return;

        SaveUIToCurrentDraft();

        if (_currentIndex < _drafts.Count - 1)
        {
            _currentIndex++;
            LoadDraftToUI(_drafts[_currentIndex]);
            RefreshNavigationUI();
            SetStatus(string.Empty);
            return;
        }

        if (!IsDraftComplete(_drafts[_currentIndex]))
        {
            SetStatus("Vui lòng nhập đầy đủ câu hỏi và 4 đáp án trước khi sang câu tiếp theo.");
            return;
        }

        _drafts.Add(new QuestionDraft());
        _currentIndex++;
        LoadDraftToUI(_drafts[_currentIndex]);
        RefreshNavigationUI();
        SetStatus(string.Empty);
    }

    public void OnBtnCreateSetClicked()
    {
        OnBtnSaveQuestionClicked();
    }

    public void OnBtnSaveQuestionClicked()
    {
        if (_isSubmitting) return;

        SaveUIToCurrentDraft();

        int teacherId = NetworkManager.Instance != null && NetworkManager.Instance.TeacherId > 0
            ? NetworkManager.Instance.TeacherId
            : PlayerPrefs.GetInt("TeacherId", 0);

        if (teacherId <= 0)
        {
            SetStatus("Chưa đăng nhập tài khoản giáo viên.");
            return;
        }

        string teacherName = !string.IsNullOrEmpty(NetworkManager.Instance?.TeacherUsername)
            ? NetworkManager.Instance.TeacherUsername
            : PlayerPrefs.GetString("TeacherUsername", "GiaoVien");

        string setTitle = questionSetInput != null && !string.IsNullOrWhiteSpace(questionSetInput.text)
            ? questionSetInput.text.Trim()
            : $"{defaultQuestionSetTitle}_{teacherName}_{DateTime.Now:HHmmss}";

        if (ContainsDelimiter(setTitle) || setTitle.Contains(":"))
        {
            SetStatus("Tên bộ câu hỏi không được chứa ký tự '|' hoặc ':'.");
            return;
        }

        List<QuestionDraft> validDrafts = new List<QuestionDraft>();
        for (int i = 0; i < _drafts.Count; i++)
        {
            QuestionDraft d = _drafts[i];
            if (IsDraftEmpty(d))
            {
                continue;
            }

            if (!IsDraftComplete(d))
            {
                SetStatus($"Câu {i + 1} chưa nhập đủ nội dung hoặc 4 đáp án.");
                return;
            }

            if (ContainsDelimiter(d.content) || ContainsDelimiter(d.optionA) ||
                ContainsDelimiter(d.optionB) || ContainsDelimiter(d.optionC) ||
                ContainsDelimiter(d.optionD))
            {
                SetStatus($"Câu {i + 1} không được chứa ký tự '|'.");
                return;
            }

            if (d.correctOption < 1 || d.correctOption > 4)
            {
                SetStatus($"Câu {i + 1} chưa chọn đáp án đúng.");
                return;
            }

            validDrafts.Add(d);
        }

        if (validDrafts.Count == 0)
        {
            SetStatus("Vui lòng nhập ít nhất 1 câu hỏi trước khi tạo bộ câu hỏi.");
            return;
        }

        if (NetworkManager.Instance == null || !NetworkManager.Instance.IsConnected)
        {
            SetStatus("Mất kết nối tới Server.");
            return;
        }

        _isSubmitting = true;
        _waitingCreateRoom = false;
        _activeSetTitle = setTitle;
        _expectedSaves = validDrafts.Count;
        _completedSaves = 0;

        SetStatus($"Đang lưu {validDrafts.Count} câu hỏi...");

        foreach (QuestionDraft d in validDrafts)
        {
            string packet = $"TEACHER_CREATE_QUESTION:{teacherId}|{setTitle}|{d.content}|{d.optionA}|{d.optionB}|{d.optionC}|{d.optionD}|{d.correctOption}";
            NetworkManager.Instance.SendPacket(packet);
        }
    }

    public void OnBtnLogoutClicked()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.LogoutTeacher();
        }
        else
        {
            PlayerPrefs.DeleteKey("TeacherId");
            PlayerPrefs.DeleteKey("TeacherUsername");
            PlayerPrefs.DeleteKey("TeacherAvatarIndex");
            PlayerPrefs.Save();
        }

        SceneManager.LoadScene("LoginScene");
    }

    private void HandleServerMessage(string message)
    {
        if (message.StartsWith("CREATE_QUESTION_SUCCESS:", StringComparison.Ordinal))
        {
            lock (_lock)
            {
                _completedSaves++;
                if (_isSubmitting && !_waitingCreateRoom && _completedSaves >= _expectedSaves)
                {
                    _waitingCreateRoom = true;
                }
            }
        }
        else if (message.StartsWith("CREATE_QUESTION_FAIL:", StringComparison.Ordinal))
        {
            string reason = message.Substring("CREATE_QUESTION_FAIL:".Length).Trim();
            lock (_lock)
            {
                _pendingError = $"Lưu câu hỏi thất bại: {reason}";
                _isSubmitting = false;
                _waitingCreateRoom = false;
            }
        }
        else if (message.Contains("CREATE_SUCCESS"))
        {
            lock (_lock)
            {
                if (_isSubmitting && _waitingCreateRoom)
                {
                    _enterMainScene = true;
                }
            }
        }
        else if (message.Contains("ROOM_EXISTS"))
        {
            lock (_lock)
            {
                if (_isSubmitting && _waitingCreateRoom)
                {
                    _pendingError = "Mã phòng bị trùng, vui lòng bấm Tạo bộ câu hỏi lại.";
                    _isSubmitting = false;
                    _waitingCreateRoom = false;
                }
            }
        }
    }

    private void Update()
    {
        bool shouldCreateRoom = false;
        bool goMainScene = false;
        string err = null;

        lock (_lock)
        {
            if (_waitingCreateRoom && string.IsNullOrEmpty(_pendingRoomCode) && !_enterMainScene)
            {
                shouldCreateRoom = true;
                _pendingRoomCode = UnityEngine.Random.Range(100000, 1000000).ToString();
            }

            if (_enterMainScene)
            {
                _enterMainScene = false;
                goMainScene = true;
            }

            if (!string.IsNullOrEmpty(_pendingError))
            {
                err = _pendingError;
                _pendingError = null;
                _pendingRoomCode = null;
            }
        }

        if (!string.IsNullOrEmpty(err))
        {
            SetStatus(err);
        }

        if (shouldCreateRoom && NetworkManager.Instance != null)
        {
            int timeSeconds = GetConfiguredTimeSeconds();
            SetStatus($"Đã lưu câu hỏi! Đang tạo phòng ({timeSeconds}s/câu)...");
            NetworkManager.Instance.SendPacket($"CREATE_ROOM:{_pendingRoomCode}:{_activeSetTitle}:{timeSeconds}");
        }

        if (goMainScene)
        {
            string teacherName = !string.IsNullOrEmpty(NetworkManager.Instance?.TeacherUsername)
                ? NetworkManager.Instance.TeacherUsername
                : PlayerPrefs.GetString("TeacherUsername", "Giáo viên");

            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.CurrentRoomPin = _pendingRoomCode;
                NetworkManager.Instance.CurrentUsername = teacherName;
            }

            PlayerPrefs.SetString("CurrentRoomPIN", _pendingRoomCode);
            PlayerPrefs.SetString("Username", teacherName);
            PlayerPrefs.Save();

            SceneManager.LoadScene(mainSceneName);
        }
    }

    private void SaveUIToCurrentDraft()
    {
        if (_currentIndex < 0 || _currentIndex >= _drafts.Count) return;

        QuestionDraft d = _drafts[_currentIndex];
        d.content = questionInput != null ? questionInput.text.Trim() : string.Empty;
        d.optionA = optionAInput != null ? optionAInput.text.Trim() : string.Empty;
        d.optionB = optionBInput != null ? optionBInput.text.Trim() : string.Empty;
        d.optionC = optionCInput != null ? optionCInput.text.Trim() : string.Empty;
        d.optionD = optionDInput != null ? optionDInput.text.Trim() : string.Empty;
        d.correctOption = GetSelectedCorrectOption();
    }

    private void LoadDraftToUI(QuestionDraft d)
    {
        if (questionInput != null) questionInput.text = d.content;
        if (optionAInput != null) optionAInput.text = d.optionA;
        if (optionBInput != null) optionBInput.text = d.optionB;
        if (optionCInput != null) optionCInput.text = d.optionC;
        if (optionDInput != null) optionDInput.text = d.optionD;

        int correct = d.correctOption >= 1 && d.correctOption <= 4 ? d.correctOption : 1;
        if (toggleA != null) toggleA.isOn = correct == 1;
        if (toggleB != null) toggleB.isOn = correct == 2;
        if (toggleC != null) toggleC.isOn = correct == 3;
        if (toggleD != null) toggleD.isOn = correct == 4;
    }

    private void RefreshNavigationUI()
    {
        if (totalQuestionsText != null)
        {
            totalQuestionsText.text = $"Câu {_currentIndex + 1} / Tổng số câu hỏi: {_drafts.Count}";
        }

        if (prevButton != null)
        {
            prevButton.interactable = _currentIndex > 0;
        }
    }

    private int GetSelectedCorrectOption()
    {
        if (toggleA != null && toggleA.isOn) return 1;
        if (toggleB != null && toggleB.isOn) return 2;
        if (toggleC != null && toggleC.isOn) return 3;
        if (toggleD != null && toggleD.isOn) return 4;
        return 1;
    }

    private static bool IsDraftEmpty(QuestionDraft d)
    {
        return string.IsNullOrWhiteSpace(d.content) &&
               string.IsNullOrWhiteSpace(d.optionA) &&
               string.IsNullOrWhiteSpace(d.optionB) &&
               string.IsNullOrWhiteSpace(d.optionC) &&
               string.IsNullOrWhiteSpace(d.optionD);
    }

    private static bool IsDraftComplete(QuestionDraft d)
    {
        return !string.IsNullOrWhiteSpace(d.content) &&
               !string.IsNullOrWhiteSpace(d.optionA) &&
               !string.IsNullOrWhiteSpace(d.optionB) &&
               !string.IsNullOrWhiteSpace(d.optionC) &&
               !string.IsNullOrWhiteSpace(d.optionD);
    }

    private static bool ContainsDelimiter(string value)
    {
        return value.Contains("|") || value.Contains("\n") || value.Contains("\r");
    }

    private void SetStatus(string msg)
    {
        if (!string.IsNullOrEmpty(msg)) Debug.Log($"[CreateQuestion] {msg}");
        if (statusText != null) statusText.text = msg;
    }

    private void OnDestroy()
    {
        if (_subscribed && NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnMessageReceived -= HandleServerMessage;
        }
    }
}
