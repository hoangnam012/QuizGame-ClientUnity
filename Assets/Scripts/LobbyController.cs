using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LobbyController : MonoBehaviour
{
    [Header("UI References")]
    public TMP_Text txtJoinCode;
    public Transform playerListContainer;
    public GameObject playerRowPrefab;

    [Header("Panels & Buttons")]
    public GameObject panelLeaderboard;
    public GameObject panelQuestion;
    public GameObject btnPlay;
    public TMP_Text txtLeaderboardTimer;

    [Header("UI Đếm Ngược & Nút")]
    public Slider timerSlider;
    public TMP_Text txtTimer;
    public GameObject[] answerButtons = new GameObject[4];
    private Color[] originalButtonColors = new Color[4];

    [Header("Màu Phản Hồi Đáp Án")]
    public Color correctColor = new Color(0.18f, 0.80f, 0.44f, 0.75f); // Xanh lá
    public Color wrongColor = new Color(0.91f, 0.30f, 0.24f, 0.75f);   // Đỏ
    public Color dimmedColor = new Color(0f, 0f, 0f, 0.35f);           // Tối nhẹ cho các nút không chọn
    private Selectable.Transition[] originalTransitions = new Selectable.Transition[4];

    [Header("UI Câu Hỏi")]
    public TMP_Text txtQuestion;
    public TMP_Text txtBtnA, txtBtnB, txtBtnC, txtBtnD;
    private int currentCorrectAnswer = -1;

    private string myUsername;
    private string currentRoomCode;

    // --- CỜ HIỆU QUẢN LÝ LUỒNG ---
    private bool isGameStarting = false;
    private bool hasGameStarted = false;
    private bool hasNewData = false;
    private string[] pendingPlayers;

    private bool hasNewQuestion = false;
    private string pendingQuestionData;

    private bool hasNewLeaderboard = false;
    private string pendingLeaderboardData;

    // --- BIẾN QUẢN LÝ THỜI GIAN VÀ ĐÁP ÁN ---
    private float currentTimer = 0f;
    private float currentTimerDuration = 10f;
    private bool isTimerRunning = false;
    private bool isLeaderboardTimer = false;
    private bool hasAnswerResult = false;
    private int correctIndexToReveal = -1;
    private int mySelectedAnswerIndex = -1;

    [Header("Khung Bạn Bè Online")]
    public GameObject panelOnlineList;

    [Header("Hiển thị Giáo viên (UserObject)")]
    public GameObject teacherUserObject;
    public TMP_Text teacherNameText;
    public Sprite[] teacherAvatarOptions;

    void Start()
    {
        currentRoomCode = !string.IsNullOrEmpty(NetworkManager.Instance?.CurrentRoomPin)
            ? NetworkManager.Instance.CurrentRoomPin
            : PlayerPrefs.GetString("CurrentRoomPIN", "000000");
        myUsername = !string.IsNullOrEmpty(NetworkManager.Instance?.CurrentUsername)
            ? NetworkManager.Instance.CurrentUsername
            : PlayerPrefs.GetString("Username", "Unknown");

        if (txtJoinCode != null)
        {
            txtJoinCode.text = currentRoomCode;
        }

        if (btnPlay != null)
        {
            btnPlay.SetActive(false);
        }

        UpdateTeacherBadge();


        NetworkManager.Instance.OnMessageReceived += HandleServerMessage;
        StartCoroutine(DelayGetLobby());

        // Lưu lại màu gốc và kiểu Transition của 4 nút đáp án
        for (int i = 0; i < 4; i++)
        {
            if (answerButtons[i] != null)
            {
                Image btnImg = answerButtons[i].GetComponent<Image>();
                if (btnImg != null) originalButtonColors[i] = btnImg.color;

                Button btnComp = answerButtons[i].GetComponent<Button>();
                if (btnComp != null) originalTransitions[i] = btnComp.transition;
            }
        }
    }
    private System.Collections.IEnumerator DelayGetLobby()
    {
        // Chờ 0.2 giây để Unity vẽ xong xuôi cái Bảng xếp hạng và Layout Group
        yield return new WaitForSeconds(0.2f);

        // Lúc này giao diện đã ổn định, mới bắt đầu xin danh sách từ Server
        NetworkManager.Instance.SendPacket($"GET_LOBBY:{currentRoomCode}");
    }

    private void HandleServerMessage(string msg)
    {
        if (msg.StartsWith("LOBBY_UPDATE:"))
        {
            string namesData = msg.Substring(13);
            pendingPlayers = namesData.Split(',');
            hasNewData = true;
        }
        else if (msg.StartsWith("GAME_STARTED:"))
        {
            string roomToStart = msg.Split(':')[1].Trim();
            if (roomToStart == currentRoomCode)
            {
                Debug.Log("Game is starting for room: " + roomToStart);
                isGameStarting = true;
            }
        }
        else if (msg.StartsWith("QUESTION:"))
        {
            pendingQuestionData = msg.Substring(9);
            hasNewQuestion = true;
        }
        else if (msg.StartsWith("LEADERBOARD:"))
        {
            pendingLeaderboardData = msg.Substring(12);
            hasNewLeaderboard = true;
        }
        else if (msg.StartsWith("ANSWER_RESULT:"))
        {
            correctIndexToReveal = int.Parse(msg.Split(':')[1].Trim());
            hasAnswerResult = true;
        }
    }
    // Hàm này để gắn vào nút bấm
    public void ToggleOnlineList()
    {
        if (panelOnlineList != null)
        {
            // Kiểm tra trạng thái hiện tại (đang bật hay tắt)
            bool isCurrentlyOpen = panelOnlineList.activeSelf;

            // Lật ngược trạng thái (đang bật thì tắt, đang tắt thì bật)
            panelOnlineList.SetActive(!isCurrentlyOpen);
        }
    }

    public void OnBtnPlayClicked()
    {
        NetworkManager.Instance.SendPacket($"START_GAME:{currentRoomCode}");
    }

    public void OnAnswerClicked(int answerIndex)
    {
        mySelectedAnswerIndex = answerIndex;
        NetworkManager.Instance.SendPacket($"ANSWER:{currentRoomCode}:{myUsername}:{answerIndex}");
        Debug.Log("Đã nộp đáp án: " + answerIndex);

        HighlightAnswerButtons(currentCorrectAnswer, answerIndex);
    }
    public void OnBtnQuitClicked()
    {
        Debug.Log("Đã bấm Quit, quay trở lại phòng chờ...");

        // 1. Tắt màn hình câu hỏi đi
        if (panelQuestion != null) panelQuestion.SetActive(false);

        // 2. Bật lại màn hình bảng xếp hạng / sảnh chờ phòng lên
        if (panelLeaderboard != null) panelLeaderboard.SetActive(true);

        // 3. (Tùy chọn) Báo cho Server biết mình rời trận đấu về lại phòng chờ
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.SendPacket($"RETURN_TO_LOBBY:{currentRoomCode}:{myUsername}");
        }
    }

    void Update()
    {
        if (isTimerRunning)
        {
            currentTimer -= Time.deltaTime;
            if (currentTimer <= 0)
            {
                currentTimer = 0;
                isTimerRunning = false;
            }

            if (isLeaderboardTimer)
            {
                if (txtLeaderboardTimer != null) txtLeaderboardTimer.text = Mathf.CeilToInt(currentTimer).ToString();
            }
            else
            {
                if (timerSlider != null) timerSlider.value = currentTimerDuration > 0f ? currentTimer / currentTimerDuration : 0f;
                if (txtTimer != null) txtTimer.text = Mathf.CeilToInt(currentTimer).ToString();
            }
        }

        if (hasNewData)
        {
            hasNewData = false;
            bool isHost = pendingPlayers != null && pendingPlayers.Length > 0 &&
                          string.Equals(pendingPlayers[0].Trim(), myUsername?.Trim(), StringComparison.OrdinalIgnoreCase);
            if (btnPlay != null)
            {
                btnPlay.SetActive(isHost && !hasGameStarted);
            }
            UpdateLeaderboardUI(pendingPlayers, false);
        }
        else if (isGameStarting)
        {
            isGameStarting = false;
            hasGameStarted = true;
            if (btnPlay != null) btnPlay.SetActive(false);
        }
        else if (hasNewQuestion)
        {
            hasNewQuestion = false;

            if (panelLeaderboard != null) panelLeaderboard.SetActive(false);
            if (panelQuestion != null) panelQuestion.SetActive(true);

            string[] qData = pendingQuestionData.Split('|');
            float questionSeconds = 10f;
            if (qData.Length >= 7 && float.TryParse(qData[6].Trim(), out float parsedSeconds) && parsedSeconds > 0f)
            {
                questionSeconds = parsedSeconds;
            }

            currentTimerDuration = questionSeconds;
            currentTimer = questionSeconds;
            isLeaderboardTimer = false;
            isTimerRunning = true;
            mySelectedAnswerIndex = -1;

            ResetAnswerButtons();

            if (qData.Length >= 6)
            {
                if (txtQuestion != null) txtQuestion.text = qData[0];
                if (txtBtnA != null) txtBtnA.text = FormatOptionText("A.", qData[1]);
                if (txtBtnB != null) txtBtnB.text = FormatOptionText("B.", qData[2]);
                if (txtBtnC != null) txtBtnC.text = FormatOptionText("C.", qData[3]);
                if (txtBtnD != null) txtBtnD.text = FormatOptionText("D.", qData[4]);

                currentCorrectAnswer = int.Parse(qData[5]);
            }
        }
        else if (hasAnswerResult)
        {
            hasAnswerResult = false;
            isTimerRunning = true;

            HighlightAnswerButtons(correctIndexToReveal, mySelectedAnswerIndex);
        }
        else if (hasNewLeaderboard)
        {
            hasNewLeaderboard = false;

            if (panelQuestion != null) panelQuestion.SetActive(false);
            if (panelLeaderboard != null) panelLeaderboard.SetActive(true);

            currentTimerDuration = 5f;
            currentTimer = 5f;
            isLeaderboardTimer = true;
            isTimerRunning = true;

            string[] playersWithScores = pendingLeaderboardData.Split('|');
            UpdateLeaderboardUI(playersWithScores, true);
        }
    }

    // Khôi phục trạng thái và màu sắc gốc của nút khi sang câu hỏi mới
    private void ResetAnswerButtons()
    {
        for (int i = 0; i < 4; i++)
        {
            if (answerButtons[i] != null)
            {
                answerButtons[i].SetActive(true);

                Button btnComp = answerButtons[i].GetComponent<Button>();
                if (btnComp != null)
                {
                    btnComp.transition = originalTransitions[i];
                    btnComp.interactable = true;
                }

                Image btnImg = answerButtons[i].GetComponent<Image>();
                if (btnImg != null) btnImg.color = originalButtonColors[i];

                Outline outline = answerButtons[i].GetComponent<Outline>();
                if (outline != null) outline.enabled = false;
            }
        }
    }

    // Đổi màu + viền Outline khi chọn đáp án: đúng -> xanh lá; sai -> đỏ ô đã chọn + xanh lá ô đúng
    private void HighlightAnswerButtons(int correctAnswerIndex, int selectedAnswerIndex)
    {
        int chosenIdx = selectedAnswerIndex - 1;

        for (int i = 0; i < 4; i++)
        {
            if (answerButtons[i] != null)
            {
                Button btnComp = answerButtons[i].GetComponent<Button>();
                if (btnComp != null)
                {
                    btnComp.transition = Selectable.Transition.None;
                    btnComp.interactable = false;
                }

                bool isCorrectOption = (i + 1 == correctAnswerIndex);
                bool isChosenWrong = (i == chosenIdx && !isCorrectOption);

                Image btnImg = answerButtons[i].GetComponent<Image>();
                if (btnImg != null)
                {
                    if (isCorrectOption)
                    {
                        btnImg.color = new Color(correctColor.r, correctColor.g, correctColor.b, 0.75f);
                    }
                    else if (isChosenWrong)
                    {
                        btnImg.color = new Color(wrongColor.r, wrongColor.g, wrongColor.b, 0.75f);
                    }
                    else
                    {
                        btnImg.color = new Color(dimmedColor.r, dimmedColor.g, dimmedColor.b, 0.35f);
                    }
                }

                Outline outline = answerButtons[i].GetComponent<Outline>();
                if (outline == null && (isCorrectOption || isChosenWrong))
                {
                    outline = answerButtons[i].AddComponent<Outline>();
                }

                if (outline != null)
                {
                    if (isCorrectOption)
                    {
                        outline.effectColor = new Color(0.18f, 1f, 0.44f, 1f);
                        outline.effectDistance = new Vector2(4f, -4f);
                        outline.enabled = true;
                    }
                    else if (isChosenWrong)
                    {
                        outline.effectColor = new Color(1f, 0.25f, 0.25f, 1f);
                        outline.effectDistance = new Vector2(4f, -4f);
                        outline.enabled = true;
                    }
                    else
                    {
                        outline.enabled = false;
                    }
                }
            }
        }
    }

    private string FormatOptionText(string prefix, string raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        raw = raw.Trim();
        if (raw.StartsWith("a.", System.StringComparison.OrdinalIgnoreCase) ||
            raw.StartsWith("b.", System.StringComparison.OrdinalIgnoreCase) ||
            raw.StartsWith("c.", System.StringComparison.OrdinalIgnoreCase) ||
            raw.StartsWith("d.", System.StringComparison.OrdinalIgnoreCase))
        {
            return raw;
        }
        return $"{prefix}  {raw}";
    }

    private void UpdateLeaderboardUI(string[] data, bool hasScore)
    {
        // 1. Xóa hết các dòng cũ
        foreach (Transform child in playerListContainer)
        {
            Destroy(child.gameObject);
        }

        float maxScore = 1f;
        if (hasScore && data.Length > 0 && data[0].Contains(":"))
        {
            string[] top1Parts = data[0].Split(':');
            if (top1Parts.Length > 1)
            {
                float.TryParse(top1Parts[1], out maxScore);
                if (maxScore <= 0) maxScore = 1f;
            }
        }

        // 2. Tạo danh sách học sinh mới
        for (int i = 0; i < data.Length; i++)
        {
            if (string.IsNullOrEmpty(data[i])) continue;

            GameObject newRow = Instantiate(playerRowPrefab, playerListContainer);

            string pName = data[i];
            string pScore = "0";
            float currentScore = 0f;

            if (hasScore && data[i].Contains(":"))
            {
                string[] parts = data[i].Split(':');
                pName = parts[0];
                pScore = parts[1];
                float.TryParse(pScore, out currentScore);
            }

            TMP_Text nameText = newRow.transform.Find("TxtName")?.GetComponent<TMP_Text>();
            if (nameText != null) nameText.text = pName;

            Image rowAvatar = newRow.transform.Find("Avatar")?.GetComponent<Image>();
            if (rowAvatar != null && IsCurrentTeacherRow(pName))
            {
                ApplyTeacherAvatarToImage(rowAvatar);
            }

            TMP_Text rankText = newRow.transform.Find("TxtRank")?.GetComponent<TMP_Text>();
            if (rankText != null) rankText.text = (i + 1).ToString();

            TMP_Text scoreText = newRow.transform.Find("TxtScore")?.GetComponent<TMP_Text>();
            if (scoreText != null) scoreText.text = pScore;

            Slider scoreSlider = newRow.transform.Find("ScoreSlider")?.GetComponent<Slider>();
            if (scoreSlider != null)
            {
                scoreSlider.value = currentScore / maxScore;
            }
        }

        // 3. Ép giao diện cập nhật lại kích thước khung cuộn ngay lập tức
        Canvas.ForceUpdateCanvases();
        RectTransform contentRect = playerListContainer.GetComponent<RectTransform>();
        if (contentRect != null)
        {
            // Tự động căn chỉnh lại Layout cho chuẩn số lượng 50 người
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
        }
    }

    public void OnBtnTeacherLogoutClicked()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.LogoutTeacher();
        }
        SceneManager.LoadScene("LoginScene");
    }

    private void UpdateTeacherBadge()
    {
        bool isTeacher = NetworkManager.Instance != null
            ? NetworkManager.Instance.TeacherId > 0
            : PlayerPrefs.GetInt("TeacherId", 0) > 0;

        if (teacherUserObject == null)
        {
            teacherUserObject = GameObject.Find("UserObject");
        }

        if (teacherUserObject == null) return;

        teacherUserObject.SetActive(isTeacher);
        if (!isTeacher) return;

        string teacherName = !string.IsNullOrEmpty(NetworkManager.Instance?.TeacherUsername)
            ? NetworkManager.Instance.TeacherUsername
            : PlayerPrefs.GetString("TeacherUsername", myUsername);

        TMP_Text nameLabel = teacherNameText != null
            ? teacherNameText
            : teacherUserObject.transform.Find("Text (TMP) (6)")?.GetComponent<TMP_Text>();

        if (nameLabel != null)
        {
            nameLabel.text = teacherName;
        }

        Image teacherAvatar = teacherUserObject.transform.Find("Image")?.GetComponent<Image>();
        ApplyTeacherAvatarToImage(teacherAvatar);
    }

    private bool IsCurrentTeacherRow(string playerName)
    {
        bool isTeacher = NetworkManager.Instance != null
            ? NetworkManager.Instance.TeacherId > 0
            : PlayerPrefs.GetInt("TeacherId", 0) > 0;
        if (!isTeacher) return false;

        string teacherName = !string.IsNullOrEmpty(NetworkManager.Instance?.TeacherUsername)
            ? NetworkManager.Instance.TeacherUsername
            : PlayerPrefs.GetString("TeacherUsername", myUsername);

        return string.Equals(playerName?.Trim(), teacherName?.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private void ApplyTeacherAvatarToImage(Image targetImage)
    {
        if (targetImage == null) return;

        if (NetworkManager.Instance != null && NetworkManager.Instance.TeacherAvatarSprite != null)
        {
            targetImage.sprite = NetworkManager.Instance.TeacherAvatarSprite;
            targetImage.color = Color.white;
        }
        else if (teacherAvatarOptions != null && teacherAvatarOptions.Length > 0)
        {
            int avatarIndex = NetworkManager.Instance != null && NetworkManager.Instance.TeacherAvatarIndex >= 0
                ? NetworkManager.Instance.TeacherAvatarIndex
                : PlayerPrefs.GetInt("TeacherAvatarIndex", 0);

            avatarIndex = Mathf.Clamp(avatarIndex, 0, teacherAvatarOptions.Length - 1);
            if (teacherAvatarOptions[avatarIndex] != null)
            {
                targetImage.sprite = teacherAvatarOptions[avatarIndex];
                targetImage.color = Color.white;
            }
        }
    }

    private void OnDestroy()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnMessageReceived -= HandleServerMessage;
        }
    }
}