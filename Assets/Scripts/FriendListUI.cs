using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using System.Collections;
using System.Collections.Generic;

public class FriendListUI : MonoBehaviour
{
    [Header("Kéo thả vào đây")]
    public Transform friendListContent; // Kéo cục 'Content' (trong FriendScrollView) vào đây
    public GameObject friendRowPrefab;  // Kéo 'FriendRowPrefab' từ thư mục Prefabs vào đây

    [Header("Random Background cho từng người chơi")]
    public Sprite[] randomBackgrounds;  // Kéo các ảnh Sprite muốn random vào đây

    private string myUsername;
    private readonly object stateLock = new object();
    private readonly HashSet<string> invitedUsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> userBackgroundIndices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    private string lastInvitedUser;
    private bool hasNewOnlineList = false;
    private bool needsRender = false;
    private string[] onlineUsers;

    void Start()
    {
        myUsername = !string.IsNullOrEmpty(NetworkManager.Instance?.CurrentUsername)
            ? NetworkManager.Instance.CurrentUsername
            : PlayerPrefs.GetString("Username", "Player");

        
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnMessageReceived += HandleServerMessage;
            // Vừa mở màn hình lên là hỏi Server xem có những ai đang Online
            NetworkManager.Instance.SendPacket("GET_ONLINE_USERS");
        }
        

        StartCoroutine(AutoRefreshRoutine());
    }
    private IEnumerator AutoRefreshRoutine()
    {
        while (true)
        {
            if (NetworkManager.Instance != null)
            {
                NetworkManager.Instance.SendPacket("GET_ONLINE_USERS");
            }
            // Cứ mỗi 2 giây gửi yêu cầu cập nhật một lần để đồng bộ tất cả các client
            yield return new WaitForSeconds(2f);
        }
    }

    private void HandleServerMessage(string msg)
    {
        // Server trả về dạng: ONLINE_LIST:User1,User2,User3
        if (msg.StartsWith("ONLINE_LIST:", StringComparison.Ordinal))
        {
            string data = msg.Substring(12).Trim();
            lock (stateLock)
            {
                onlineUsers = data.Split(',');
                hasNewOnlineList = true;
            }
        }
        else if (msg.StartsWith("INVITE_REJECTED:", StringComparison.Ordinal))
        {
            string rejectedUser = msg.Substring("INVITE_REJECTED:".Length).Trim();
            lock (stateLock)
            {
                invitedUsers.Remove(rejectedUser);
                needsRender = true;
            }
        }
        else if (msg.StartsWith("INVITE_ERROR:", StringComparison.Ordinal))
        {
            string errorCode = msg.Substring("INVITE_ERROR:".Length).Trim();
            if (!string.Equals(errorCode, "INVITE_ALREADY_SENT", StringComparison.Ordinal))
            {
                lock (stateLock)
                {
                    if (!string.IsNullOrEmpty(lastInvitedUser))
                    {
                        invitedUsers.Remove(lastInvitedUser);
                    }
                    needsRender = true;
                }
            }
        }
    }

    void Update()
    {
        string[] usersToRender = null;
        lock (stateLock)
        {
            if (hasNewOnlineList || needsRender)
            {
                hasNewOnlineList = false;
                needsRender = false;
                usersToRender = onlineUsers;
            }
        }

        if (usersToRender != null)
        {
            RenderFriendList(usersToRender);
        }
    }

    public void RenderFriendList(string[] users)
    {
        if (friendListContent == null || friendRowPrefab == null) return;

        // 1. Dọn sạch các dòng cũ
        foreach (Transform child in friendListContent)
        {
            Destroy(child.gameObject);
        }

        // 2. Sinh ra từng dòng người chơi kèm nút Thách đấu
        foreach (string userEntry in users)
        {
            string trimmedEntry = userEntry.Trim();
            if (string.IsNullOrEmpty(trimmedEntry)) continue;

            string[] entryParts = trimmedEntry.Split('|');
            string cleanName = entryParts[0].Trim();
            bool isInRoom = entryParts.Length >= 2 && entryParts[1].Trim() == "1";

            // Bỏ qua chuỗi rỗng hoặc chính tên của mình
            if (string.IsNullOrEmpty(cleanName) || string.Equals(cleanName, myUsername, StringComparison.OrdinalIgnoreCase)) continue;

            GameObject newRow = Instantiate(friendRowPrefab, friendListContent);

            // Random background Sprite theo từng người chơi (giữ nguyên khi auto-refresh)
            ApplyRandomBackground(newRow, cleanName);

            // Gán tên người chơi
            TMP_Text txtName = newRow.transform.Find("TxtFriendName")?.GetComponent<TMP_Text>();
            if (txtName != null) txtName.text = cleanName;

            // Gán sự kiện bấm nút "Thách đấu" (hỗ trợ cả tên BtnInvite hoặc Button mặc định của Unity)
            Button btnInvite = newRow.transform.Find("BtnInvite")?.GetComponent<Button>()
                ?? newRow.transform.Find("Button")?.GetComponent<Button>()
                ?? newRow.GetComponentInChildren<Button>();

            if (btnInvite != null)
            {
                bool alreadyInvited;
                lock (stateLock)
                {
                    alreadyInvited = invitedUsers.Contains(cleanName);
                }

                TMP_Text btnText = btnInvite.GetComponentInChildren<TMP_Text>();
                if (isInRoom)
                {
                    if (btnText != null) btnText.text = "Đang trong phòng";
                    btnInvite.interactable = false;
                }
                else if (alreadyInvited)
                {
                    if (btnText != null) btnText.text = "Đã mời";
                    btnInvite.interactable = false;
                }
                else
                {
                    if (btnText != null) btnText.text = "Thách đấu";
                    btnInvite.interactable = true;
                    string targetFriend = cleanName;
                    btnInvite.onClick.AddListener(() => OnClickInviteFriend(targetFriend, btnInvite));
                }
            }
        }

        // 3. Ép khung trượt tính lại chiều dài để lăn chuột mượt
        Canvas.ForceUpdateCanvases();
        RectTransform contentRect = friendListContent.GetComponent<RectTransform>();
        if (contentRect != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRect);
        }
    }

    private void OnClickInviteFriend(string targetUser, Button btn)
    {
        Debug.Log($"[Thách đấu] Đã gửi lời mời tới: {targetUser}");

        lock (stateLock)
        {
            invitedUsers.Add(targetUser);
            lastInvitedUser = targetUser;
        }

        // Đổi chữ trên nút thành "Đã mời" và khóa nút lại
        TMP_Text btnText = btn.GetComponentInChildren<TMP_Text>();
        if (btnText != null) btnText.text = "Đã mời";
        btn.interactable = false;

        // Gửi gói tin qua TCP Server
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.SendPacket($"INVITE:{myUsername}:{targetUser}");
        }
    }

    private void ApplyRandomBackground(GameObject row, string username)
    {
        if (randomBackgrounds == null || randomBackgrounds.Length == 0) return;

        Image rowImage = row.GetComponent<Image>();
        if (rowImage == null) return;

        if (!userBackgroundIndices.TryGetValue(username, out int index) || index >= randomBackgrounds.Length)
        {
            index = UnityEngine.Random.Range(0, randomBackgrounds.Length);
            userBackgroundIndices[username] = index;
        }

        Sprite chosenSprite = randomBackgrounds[index];
        if (chosenSprite != null)
        {
            rowImage.sprite = chosenSprite;
            rowImage.color = Color.white;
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