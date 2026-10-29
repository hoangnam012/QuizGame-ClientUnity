using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class FriendListUI : MonoBehaviour
{
    [Header("Kéo thả vào đây")]
    public Transform friendListContent; // Kéo cục 'Content' (trong FriendScrollView) vào đây
    public GameObject friendRowPrefab;  // Kéo 'FriendRowPrefab' từ thư mục Prefabs vào đây

    private string myUsername;
    private bool hasNewOnlineList = false;
    private string[] onlineUsers;

    void Start()
    {
        myUsername = PlayerPrefs.GetString("Username", "Player");

        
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
        if (msg.StartsWith("ONLINE_LIST:"))
        {
            string data = msg.Substring(12).Trim();
            onlineUsers = data.Split(',');
            hasNewOnlineList = true;
        }
    }

    void Update()
    {
        if (hasNewOnlineList)
        {
            hasNewOnlineList = false;
            RenderFriendList(onlineUsers);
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
        foreach (string user in users)
        {
            string cleanName = user.Trim();
            // Bỏ qua chuỗi rỗng hoặc chính tên của mình
            if (string.IsNullOrEmpty(cleanName) || cleanName == myUsername) continue;

            GameObject newRow = Instantiate(friendRowPrefab, friendListContent);

            // Gán tên người chơi
            TMP_Text txtName = newRow.transform.Find("TxtFriendName")?.GetComponent<TMP_Text>();
            if (txtName != null) txtName.text = cleanName;

            // Gán sự kiện bấm nút "Thách đấu"
            Button btnInvite = newRow.transform.Find("BtnInvite")?.GetComponent<Button>();
            if (btnInvite != null)
            {
                string targetFriend = cleanName;
                btnInvite.onClick.AddListener(() => OnClickInviteFriend(targetFriend, btnInvite));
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

    private void OnDestroy()
    {
        if (NetworkManager.Instance != null)
        {
            NetworkManager.Instance.OnMessageReceived -= HandleServerMessage;
        }
    }
}