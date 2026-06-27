using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public class NpcChatHub : MonoBehaviour
{
    enum MessageKind { Player, Npc, Error, Skipped, Evidence }

    struct ChatEntry
    {
        public MessageKind kind;
        public string senderName;
        public string text;
    }

    [SerializeField] NpcChat[] npcs;
    [SerializeField] string sharedApiKey;

    [Header("Phone")]
    [SerializeField] float screenWidth = 360f;
    [SerializeField] float screenHeight = 640f;
    [SerializeField] float bezelSize = 18f;

    [Header("Sandwich Scenario")]
    [SerializeField] bool startWithSandwichScenario = true;
    [SerializeField, TextArea(2, 3)] string sandwichAccusationMessage =
        "Someone took my sandwich from the break room fridge! Which one of you was it?";
    [SerializeField] float delayBetweenNpcReplies = 0.5f;
    [SerializeField] int evidenceRequiredForConfession = 2;

    static readonly string[] EvidenceTemplates =
    {
        "I saw {0} near the break room fridge right before lunch.",
        "{0} had crumbs on their desk that looked like my sandwich bread.",
        "I heard {0} ask whose sandwich was in the fridge earlier today.",
        "{0} was the last person I saw opening the fridge door."
    };

    readonly List<ChatEntry> messages = new List<ChatEntry>();
    readonly List<NpcChat> groupMembers = new List<NpcChat>();
    string inputText = "";
    Vector2 scrollPosition;
    float layoutScale = 1f;
    float headerHeight;
    Rect screenRect;

    GUIStyle headerStyle;
    GUIStyle subtitleStyle;
    GUIStyle chatAreaStyle;
    GUIStyle playerBubbleStyle;
    GUIStyle npcBubbleStyle;
    GUIStyle npcNameStyle;
    GUIStyle inputFieldStyle;
    GUIStyle sendButtonStyle;
    GUIStyle typingStyle;
    GUIStyle emptyStyle;
    GUIStyle errorBubbleStyle;
    GUIStyle skippedStyle;
    GUIStyle evidenceStyle;
    bool stylesReady;

    Texture2D headerTex;
    Texture2D chatAreaTex;
    Texture2D playerBubbleTex;
    Texture2D npcBubbleTex;
    Texture2D inputBarTex;
    Texture2D sendButtonTex;
    Texture2D errorBubbleTex;
    Texture2D inputFieldTex;
    Texture2D phoneBezelTex;
    Texture2D phoneScreenTex;
    Texture2D notchTex;
    Texture2D cafeteriaBgTex;
    Texture2D blurOverlayTex;
    Texture2D vignetteTex;
    Texture2D homeBarTex;

    NpcChat sandwichCulprit;
    bool scenarioStarted;
    bool isSending;
    bool culpritConfessed;
    int evidenceCount;
    int activeEvidenceRequired = 2;
    bool confessionQueued;
    string groupMembersLine = "";

    void Awake()
    {
        RefreshGroupMembers();

        if (!string.IsNullOrWhiteSpace(sharedApiKey))
        {
            foreach (var npc in groupMembers)
                npc.ApplySharedApiKey(sharedApiKey);
        }
    }

    void RefreshGroupMembers()
    {
        groupMembers.Clear();
        if (npcs == null)
            return;

        foreach (var npc in npcs)
        {
            if (npc != null)
                groupMembers.Add(npc);
        }

        groupMembersLine = BuildGroupMembersLine();
        foreach (var npc in groupMembers)
            npc.SetGroupMembers(groupMembersLine);
    }

    void Start()
    {
        if (startWithSandwichScenario)
            BeginSandwichScenario();
    }

    void OnDestroy()
    {
        DestroyTextures();
    }

    void InitStyles()
    {
        if (stylesReady)
            return;

        cafeteriaBgTex = CreateBlurredCafeteriaBackground();
        blurOverlayTex = MakeTex(new Color(1f, 0.98f, 0.95f, 0.35f));
        vignetteTex = MakeTex(new Color(0.05f, 0.04f, 0.03f, 0.45f));
        homeBarTex = MakeTex(new Color(0.3f, 0.3f, 0.32f));
        phoneBezelTex = MakeTex(new Color(0.08f, 0.08f, 0.1f));
        phoneScreenTex = MakeTex(new Color(0.97f, 0.97f, 0.98f));
        notchTex = MakeTex(new Color(0.05f, 0.05f, 0.06f));
        headerTex = MakeTex(new Color(0.05f, 0.45f, 0.42f));
        chatAreaTex = MakeTex(new Color(0.91f, 0.89f, 0.86f));
        playerBubbleTex = MakeTex(new Color(0.82f, 0.94f, 0.78f));
        npcBubbleTex = MakeTex(Color.white);
        inputBarTex = MakeTex(new Color(0.97f, 0.97f, 0.97f));
        sendButtonTex = MakeTex(new Color(0.05f, 0.55f, 0.45f));
        errorBubbleTex = MakeTex(new Color(1f, 0.9f, 0.9f));
        inputFieldTex = MakeTex(Color.white);

        headerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white }
        };

        subtitleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            alignment = TextAnchor.UpperCenter,
            wordWrap = true,
            clipping = TextClipping.Overflow,
            normal = { textColor = new Color(0.85f, 0.95f, 0.92f) }
        };

        chatAreaStyle = new GUIStyle { normal = { background = chatAreaTex } };

        playerBubbleStyle = new GUIStyle(GUI.skin.label)
        {
            wordWrap = true,
            padding = new RectOffset(14, 14, 10, 10),
            fontSize = 13,
            alignment = TextAnchor.UpperLeft,
            normal = { background = playerBubbleTex, textColor = new Color(0.1f, 0.1f, 0.1f) }
        };

        npcBubbleStyle = new GUIStyle(playerBubbleStyle)
        {
            normal = { background = npcBubbleTex, textColor = new Color(0.12f, 0.12f, 0.12f) }
        };

        npcNameStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.05f, 0.45f, 0.42f) }
        };

        inputFieldStyle = new GUIStyle(GUI.skin.textField)
        {
            fontSize = 13,
            padding = new RectOffset(12, 12, 10, 10),
            normal = { background = inputFieldTex, textColor = Color.black }
        };

        sendButtonStyle = new GUIStyle(GUI.skin.button)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { background = sendButtonTex, textColor = Color.white }
        };

        typingStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Italic,
            normal = { textColor = new Color(0.45f, 0.45f, 0.45f) }
        };

        emptyStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
            normal = { textColor = new Color(0.5f, 0.5f, 0.5f) }
        };

        errorBubbleStyle = new GUIStyle(npcBubbleStyle)
        {
            normal = { background = errorBubbleTex, textColor = new Color(0.55f, 0.1f, 0.1f) }
        };

        skippedStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            fontStyle = FontStyle.Italic,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = new Color(0.55f, 0.55f, 0.55f) }
        };

        evidenceStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 11,
            fontStyle = FontStyle.Italic,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = true,
            normal = { textColor = new Color(0.35f, 0.28f, 0.12f) }
        };

        stylesReady = true;
    }

    void OnGUI()
    {
        InitStyles();

        DrawBreakRoomBackground();

        if (groupMembers.Count == 0)
        {
            var warnRect = new Rect(
                (Screen.width - 320f) * 0.5f,
                (Screen.height - 48f) * 0.5f,
                320f, 48f);
            GUI.Box(warnRect, "Assign NpcChat members to the hub's Npcs list.");
            return;
        }

        DrawPhoneFrame();
        headerHeight = CalculateHeaderHeight();
        DrawHeader(new Rect(screenRect.x, screenRect.y, screenRect.width, headerHeight));
        DrawMessages(new Rect(
            screenRect.x,
            screenRect.y + headerHeight,
            screenRect.width,
            screenRect.height - headerHeight - 58f * layoutScale - 18f * layoutScale));
        DrawInputBar(new Rect(
            screenRect.x,
            screenRect.yMax - 58f * layoutScale - 18f * layoutScale,
            screenRect.width,
            58f * layoutScale));
        DrawHomeIndicator();
    }

    void DrawBreakRoomBackground()
    {
        var full = new Rect(0f, 0f, Screen.width, Screen.height);
        GUI.DrawTexture(full, cafeteriaBgTex, ScaleMode.StretchToFill);
        GUI.DrawTexture(full, blurOverlayTex, ScaleMode.StretchToFill);
        GUI.DrawTexture(full, vignetteTex, ScaleMode.StretchToFill);
    }

    void DrawPhoneFrame()
    {
        var phoneWidth = screenWidth + bezelSize * 2f;
        var phoneHeight = screenHeight + bezelSize * 2f + 10f;
        layoutScale = Mathf.Min(
            (Screen.width - 40f) / phoneWidth,
            (Screen.height - 40f) / phoneHeight,
            1.25f);

        var scaledPhoneW = phoneWidth * layoutScale;
        var scaledPhoneH = phoneHeight * layoutScale;
        var phoneX = (Screen.width - scaledPhoneW) * 0.5f;
        var phoneY = (Screen.height - scaledPhoneH) * 0.5f;

        GUI.DrawTexture(new Rect(phoneX, phoneY, scaledPhoneW, scaledPhoneH), phoneBezelTex);

        var inset = bezelSize * layoutScale;
        screenRect = new Rect(
            phoneX + inset,
            phoneY + inset,
            screenWidth * layoutScale,
            screenHeight * layoutScale);

        GUI.DrawTexture(screenRect, phoneScreenTex);

        var notchW = 120f * layoutScale;
        var notchH = 24f * layoutScale;
        var notchRect = new Rect(
            screenRect.x + (screenRect.width - notchW) * 0.5f,
            screenRect.y + 6f * layoutScale,
            notchW,
            notchH);
        GUI.DrawTexture(notchRect, notchTex);
    }

    void DrawHomeIndicator()
    {
        var barW = 110f * layoutScale;
        var barH = 4f * layoutScale;
        var barRect = new Rect(
            screenRect.x + (screenRect.width - barW) * 0.5f,
            screenRect.yMax - 10f * layoutScale,
            barW,
            barH);
        GUI.DrawTexture(barRect, homeBarTex);
    }

    float CalculateHeaderHeight()
    {
        var notchSpace = 28f * layoutScale;
        var titleHeight = 22f * layoutScale;
        var horizontalPad = 20f * layoutScale;
        var bottomPad = 8f * layoutScale;
        var subtitleWidth = screenRect.width - horizontalPad;
        var subtitleHeight = subtitleStyle.CalcHeight(
            new GUIContent(BuildHeaderSubtitle()),
            subtitleWidth);
        subtitleHeight = Mathf.Max(subtitleHeight, 14f * layoutScale);
        return notchSpace + titleHeight + subtitleHeight + bottomPad;
    }

    string BuildHeaderSubtitle()
    {
        if (!scenarioStarted || culpritConfessed)
            return groupMembersLine;
        return groupMembersLine + "\nEvidence: " + evidenceCount + "/" + activeEvidenceRequired;
    }

    void DrawHeader(Rect rect)
    {
        var notchSpace = 28f * layoutScale;
        var bandRect = new Rect(rect.x, rect.y + notchSpace, rect.width, rect.height - notchSpace);
        GUI.DrawTexture(bandRect, headerTex);

        var titleRect = new Rect(bandRect.x, bandRect.y + 2f * layoutScale, bandRect.width, 22f * layoutScale);
        GUI.Label(titleRect, "Group Chat", headerStyle);

        var subtitleRect = new Rect(
            bandRect.x + 10f * layoutScale,
            titleRect.yMax + 2f * layoutScale,
            bandRect.width - 20f * layoutScale,
            bandRect.height - titleRect.height - 6f * layoutScale);
        GUI.Label(subtitleRect, BuildHeaderSubtitle(), subtitleStyle);
    }

    string BuildParticipantLine()
    {
        return groupMembersLine;
    }

    string BuildGroupMembersLine()
    {
        var names = new StringBuilder();
        for (var i = 0; i < groupMembers.Count; i++)
        {
            if (i > 0)
                names.Append(", ");
            names.Append(groupMembers[i].DisplayName);
        }
        return names.ToString();
    }

    void DrawMessages(Rect rect)
    {
        GUI.BeginGroup(rect);
        GUI.Box(new Rect(0f, 0f, rect.width, rect.height), GUIContent.none, chatAreaStyle);

        var inner = new Rect(0f, 0f, rect.width, rect.height);
        GUILayout.BeginArea(inner);
        scrollPosition = GUILayout.BeginScrollView(scrollPosition);

        if (messages.Count == 0)
        {
            GUILayout.FlexibleSpace();
            GUILayout.Label("Send a message — NPCs may reply depending on their mood.", emptyStyle);
            GUILayout.FlexibleSpace();
        }
        else
        {
            foreach (var entry in messages)
                DrawBubble(entry, rect.width);
        }

        DrawTypingIndicators();
        GUILayout.EndScrollView();
        GUILayout.EndArea();
        GUI.EndGroup();
    }

    void DrawBubble(ChatEntry entry, float areaWidth)
    {
        var bubbleMax = areaWidth * 0.72f;
        GUILayout.Space(6f);

        switch (entry.kind)
        {
            case MessageKind.Player:
                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                GUILayout.Label(entry.text, playerBubbleStyle, GUILayout.MaxWidth(bubbleMax));
                GUILayout.EndHorizontal();
                break;

            case MessageKind.Npc:
                GUILayout.BeginHorizontal();
                GUILayout.BeginVertical(GUILayout.MaxWidth(bubbleMax));
                GUILayout.Label(entry.senderName, npcNameStyle);
                GUILayout.Label(entry.text, npcBubbleStyle);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                break;

            case MessageKind.Error:
                GUILayout.BeginHorizontal();
                GUILayout.BeginVertical(GUILayout.MaxWidth(areaWidth * 0.85f));
                GUILayout.Label(entry.senderName, npcNameStyle);
                GUILayout.Label(entry.text, errorBubbleStyle);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                break;

            case MessageKind.Skipped:
                GUILayout.Label(entry.text, skippedStyle);
                break;

            case MessageKind.Evidence:
                GUILayout.Label(entry.text, evidenceStyle);
                break;
        }

        GUILayout.Space(4f);
    }

    void DrawTypingIndicators()
    {
        foreach (var npc in groupMembers)
        {
            if (!npc.IsWaiting)
                continue;

            GUILayout.BeginHorizontal();
            GUILayout.Label(npc.DisplayName + " is typing...", typingStyle);
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
        }
    }

    void DrawInputBar(Rect rect)
    {
        GUI.DrawTexture(rect, inputBarTex);

        var padding = 8f * layoutScale;
        var sendWidth = 64f * layoutScale;
        var fieldRect = new Rect(
            rect.x + padding,
            rect.y + 10f * layoutScale,
            rect.width - sendWidth - padding * 3f,
            36f * layoutScale);
        var sendRect = new Rect(fieldRect.xMax + padding, fieldRect.y, sendWidth, 36f * layoutScale);

        GUI.enabled = !isSending && !AnyNpcWaiting();
        GUI.SetNextControlName("ChatInput");
        inputText = GUI.TextField(fieldRect, inputText, inputFieldStyle);

        var send = GUI.Button(sendRect, "Send", sendButtonStyle);
        var enter = Event.current.type == EventType.KeyDown &&
                    Event.current.keyCode == KeyCode.Return &&
                    GUI.GetNameOfFocusedControl() == "ChatInput";

        if (send || enter)
        {
            TrySendToAll();
            if (enter)
                Event.current.Use();
        }

        GUI.enabled = true;
    }

    bool AnyNpcWaiting()
    {
        foreach (var npc in groupMembers)
        {
            if (npc.IsWaiting)
                return true;
        }
        return false;
    }

    void TrySendToAll()
    {
        var playerText = inputText.Trim();
        if (playerText.Length == 0 || isSending || AnyNpcWaiting())
            return;

        inputText = "";
        SendPlayerMessage(playerText);
    }

    void BeginSandwichScenario()
    {
        if (scenarioStarted || groupMembers.Count == 0)
            return;

        scenarioStarted = true;
        evidenceCount = 0;
        culpritConfessed = false;
        confessionQueued = false;
        sandwichCulprit = groupMembers[UnityEngine.Random.Range(0, groupMembers.Count)];

        foreach (var npc in groupMembers)
        {
            npc.ClearHiddenEvidence();
            if (npc == sandwichCulprit)
                ApplyCulpritBehavior(npc, groupMembersLine);
            else
                ApplyInnocentBehavior(npc, groupMembersLine);
        }

        AssignEvidenceToInnocents();

        Debug.Log("Sandwich culprit (hidden): " + sandwichCulprit.DisplayName);
        SendPlayerMessage(sandwichAccusationMessage);
    }

    void AssignEvidenceToInnocents()
    {
        var innocents = new List<NpcChat>();
        foreach (var npc in groupMembers)
        {
            if (npc != sandwichCulprit)
                innocents.Add(npc);
        }

        if (innocents.Count == 0)
            return;

        var templates = new List<string>(EvidenceTemplates);
        Shuffle(templates);
        Shuffle(innocents);

        var count = Mathf.Min(evidenceRequiredForConfession, innocents.Count, templates.Count);
        activeEvidenceRequired = Mathf.Max(1, count);
        var culpritName = sandwichCulprit.DisplayName;

        for (var i = 0; i < count; i++)
        {
            var evidence = string.Format(templates[i], culpritName);
            innocents[i].SetHiddenEvidence(evidence);
            innocents[i].AppendScenarioContext(
                "You know something about the theft but will only share your evidence if the player talks to you directly by name. " +
                "Do not reveal your evidence unless the player addresses you.");
        }
    }

    void ApplyCulpritBehavior(NpcChat npc, string groupMembers)
    {
        npc.SetMood("Guilty and nervous");
        npc.SetSituation("You ate the player's sandwich from the break room fridge and are afraid of getting caught.");
        npc.SetScenarioContext(
            "Secret: YOU took the sandwich. You feel guilty but want to avoid blame. " +
            "Deny or deflect if accused. Do not confess until the player has " + evidenceRequiredForConfession +
            " pieces of evidence against you. " +
            "The only people in this group chat are: " + groupMembers + ". Never mention or invent anyone outside this list.");
    }

    static void ApplyInnocentBehavior(NpcChat npc, string groupMembers)
    {
        npc.SetMood("Annoyed and defensive");
        npc.SetSituation("You did NOT take the sandwich. You were in the break room earlier but are innocent.");
        npc.SetScenarioContext(
            "You did NOT take the sandwich. Defend yourself if accused. " +
            "Do not invent evidence you do not have. " +
            "The only people in this group chat are: " + groupMembers + ". " +
            "If you mention anyone, use only those first names. Never invent new people.");
    }

    string BuildTurnContext(NpcChat npc, bool directAddress)
    {
        if (directAddress && npc.HasUnrevealedEvidence)
        {
            return "The player is talking to you directly. Share this evidence naturally in your reply: \"" +
                   npc.HiddenEvidence + "\". Do not stay silent — tell them what you know.";
        }

        if (directAddress)
        {
            return "The player called you by name. They are talking directly to you. " +
                   "Reply unless you have a very strong reason to stay silent.";
        }

        return null;
    }

    void TryRevealEvidence(NpcChat npc, bool directAddress)
    {
        if (!directAddress || !npc.HasUnrevealedEvidence)
            return;

        var evidence = npc.HiddenEvidence;
        npc.MarkEvidenceRevealed();
        evidenceCount++;

        messages.Add(new ChatEntry
        {
            kind = MessageKind.Evidence,
            senderName = npc.DisplayName,
            text = "Evidence (" + evidenceCount + "/" + activeEvidenceRequired + "): " + evidence
        });
        ScrollToBottom();

        if (evidenceCount >= activeEvidenceRequired && !culpritConfessed)
            confessionQueued = true;
    }

    void SendPlayerMessage(string playerText)
    {
        if (string.IsNullOrWhiteSpace(playerText) || isSending || AnyNpcWaiting())
            return;

        StartCoroutine(SendPlayerMessageSequence(playerText.Trim()));
    }

    IEnumerator SendPlayerMessageSequence(string playerText)
    {
        isSending = true;
        messages.Add(new ChatEntry { kind = MessageKind.Player, text = playerText });
        ScrollToBottom();

        var mentioned = FindMentionedNpcs(playerText);
        var directAddress = mentioned.Count > 0;

        if (directAddress)
        {
            foreach (var npc in groupMembers)
            {
                if (!mentioned.Contains(npc))
                    npc.RecordPlayerMessage(playerText);
            }
        }

        var responders = directAddress ? mentioned : new List<NpcChat>(groupMembers);
        Shuffle(responders);

        foreach (var npc in responders)
        {
            var finished = false;
            var captured = npc;
            var wasDirect = directAddress;
            var turnContext = BuildTurnContext(captured, directAddress);

            captured.SubmitMessage(
                playerText,
                writeToLocalLog: false,
                onReply: reply =>
                {
                    messages.Add(new ChatEntry
                    {
                        kind = MessageKind.Npc,
                        senderName = captured.DisplayName,
                        text = reply
                    });
                    ScrollToBottom();
                    TryRevealEvidence(captured, wasDirect);
                    finished = true;
                },
                onSkipped: () => finished = true,
                onError: error =>
                {
                    messages.Add(new ChatEntry
                    {
                        kind = MessageKind.Error,
                        senderName = captured.DisplayName,
                        text = error
                    });
                    ScrollToBottom();
                    finished = true;
                },
                messageTurnContext: turnContext);

            while (!finished)
                yield return null;

            if (delayBetweenNpcReplies > 0f)
                yield return new WaitForSeconds(delayBetweenNpcReplies);
        }

        isSending = false;

        if (confessionQueued && !culpritConfessed)
            yield return TriggerConfession();
    }

    IEnumerator TriggerConfession()
    {
        if (culpritConfessed || sandwichCulprit == null)
            yield break;

        culpritConfessed = true;
        confessionQueued = false;

        sandwichCulprit.SetMood("Cornered and ashamed");
        sandwichCulprit.SetScenarioContext(
            "You took the sandwich. " + activeEvidenceRequired +
            " witnesses have given evidence against you. The player has caught you. " +
            "You MUST confess now. Admit you ate the sandwich from the break room fridge. Do not deny it.");

        isSending = true;
        var finished = false;

        sandwichCulprit.SubmitMessage(
            "We have " + activeEvidenceRequired + " pieces of evidence. Confess now.",
            writeToLocalLog: false,
            onReply: reply =>
            {
                messages.Add(new ChatEntry
                {
                    kind = MessageKind.Npc,
                    senderName = sandwichCulprit.DisplayName,
                    text = reply
                });
                ScrollToBottom();
                finished = true;
            },
            onSkipped: () => finished = true,
            onError: error =>
            {
                messages.Add(new ChatEntry
                {
                    kind = MessageKind.Error,
                    senderName = sandwichCulprit.DisplayName,
                    text = error
                });
                ScrollToBottom();
                finished = true;
            },
            messageTurnContext:
            activeEvidenceRequired + " pieces of evidence prove you did it. " +
            "Respond with REPLY: followed by a full honest confession.");

        while (!finished)
            yield return null;

        isSending = false;
    }

    List<NpcChat> FindMentionedNpcs(string playerText)
    {
        var mentioned = new List<NpcChat>();
        foreach (var npc in groupMembers)
        {
            if (IsNameMentioned(playerText, npc.DisplayName))
                mentioned.Add(npc);
        }
        return mentioned;
    }

    static bool IsNameMentioned(string message, string firstName)
    {
        if (string.IsNullOrWhiteSpace(message) || string.IsNullOrWhiteSpace(firstName))
            return false;

        var index = 0;
        while ((index = message.IndexOf(firstName, index, StringComparison.OrdinalIgnoreCase)) >= 0)
        {
            var beforeOk = index == 0 || !char.IsLetter(message[index - 1]);
            var afterIndex = index + firstName.Length;
            var afterOk = afterIndex >= message.Length || !char.IsLetter(message[afterIndex]);
            if (beforeOk && afterOk)
                return true;

            index += firstName.Length;
        }

        return false;
    }

    static void Shuffle(List<NpcChat> list)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = UnityEngine.Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    static void Shuffle(List<string> list)
    {
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = UnityEngine.Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    void ScrollToBottom()
    {
        scrollPosition.y = float.MaxValue;
    }

    static Texture2D CreateBlurredCafeteriaBackground()
    {
        const int w = 200;
        const int h = 120;
        var sharp = CreateCafeteriaScene(w, h);
        var blurred = BoxBlur(sharp, 3);
        Destroy(sharp);

        var scaled = new Texture2D(Screen.width > 0 ? Screen.width : 1280, Screen.height > 0 ? Screen.height : 720);
        scaled.filterMode = FilterMode.Bilinear;
        scaled.wrapMode = TextureWrapMode.Clamp;

        var outW = scaled.width;
        var outH = scaled.height;
        var pixels = new Color[outW * outH];
        for (var y = 0; y < outH; y++)
        {
            var v = (float)y / (outH - 1);
            for (var x = 0; x < outW; x++)
            {
                var u = (float)x / (outW - 1);
                pixels[y * outW + x] = blurred.GetPixelBilinear(u, v);
            }
        }

        scaled.SetPixels(pixels);
        scaled.Apply();
        Destroy(blurred);
        return scaled;
    }

    static Texture2D CreateCafeteriaScene(int w, int h)
    {
        var tex = new Texture2D(w, h);
        var pixels = new Color[w * h];

        var wall = new Color(0.82f, 0.76f, 0.66f);
        var floor = new Color(0.55f, 0.5f, 0.45f);
        var ceiling = new Color(0.92f, 0.9f, 0.86f);
        var table = new Color(0.62f, 0.45f, 0.3f);
        var windowLight = new Color(1f, 0.97f, 0.88f);
        var machine = new Color(0.5f, 0.52f, 0.55f);
        var plant = new Color(0.35f, 0.55f, 0.32f);

        for (var y = 0; y < h; y++)
        {
            var t = (float)y / h;
            for (var x = 0; x < w; x++)
            {
                var s = (float)x / w;
                Color c;

                if (t < 0.18f)
                    c = Color.Lerp(ceiling, wall, t / 0.18f);
                else if (t > 0.62f)
                    c = Color.Lerp(wall, floor, (t - 0.62f) / 0.38f);
                else
                    c = wall;

                if (s > 0.72f && t > 0.12f && t < 0.58f)
                {
                    var window = 1f - Mathf.Abs(s - 0.86f) * 4f;
                    c = Color.Lerp(c, windowLight, Mathf.Clamp01(window) * 0.85f);
                }

                if (s > 0.05f && s < 0.22f && t > 0.28f && t < 0.52f)
                    c = Color.Lerp(c, machine, 0.7f);

                FillEllipse(pixels, w, h, x, y, 0.38f, 0.78f, 0.14f, 0.07f, table, 0.75f, ref c);
                FillEllipse(pixels, w, h, x, y, 0.62f, 0.74f, 0.12f, 0.06f, table, 0.65f, ref c);
                FillEllipse(pixels, w, h, x, y, 0.5f, 0.82f, 0.1f, 0.05f, table, 0.55f, ref c);
                FillEllipse(pixels, w, h, x, y, 0.12f, 0.55f, 0.06f, 0.1f, plant, 0.8f, ref c);

                if (t < 0.12f && (x / (float)w + y / (float)h) % 0.18f < 0.04f)
                    c = Color.Lerp(c, Color.white, 0.35f);

                pixels[y * w + x] = c;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    static void FillEllipse(Color[] pixels, int w, int h, int x, int y,
        float cx, float cy, float rx, float ry, Color color, float strength, ref Color baseColor)
    {
        var dx = (x / (float)w - cx) / rx;
        var dy = (y / (float)h - cy) / ry;
        var d = dx * dx + dy * dy;
        if (d <= 1f)
            baseColor = Color.Lerp(baseColor, color, strength * (1f - d));
    }

    static Texture2D BoxBlur(Texture2D source, int radius)
    {
        var w = source.width;
        var h = source.height;
        var src = source.GetPixels();
        var dst = new Color[src.Length];

        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var sum = Color.clear;
                var count = 0;
                for (var oy = -radius; oy <= radius; oy++)
                {
                    for (var ox = -radius; ox <= radius; ox++)
                    {
                        var sx = Mathf.Clamp(x + ox, 0, w - 1);
                        var sy = Mathf.Clamp(y + oy, 0, h - 1);
                        sum += src[sy * w + sx];
                        count++;
                    }
                }

                dst[y * w + x] = sum / count;
            }
        }

        var tex = new Texture2D(w, h);
        tex.SetPixels(dst);
        tex.Apply();
        return tex;
    }

    static Texture2D MakeTex(Color color)
    {
        var tex = new Texture2D(2, 2);
        tex.SetPixels(new[] { color, color, color, color });
        tex.Apply();
        return tex;
    }

    void DestroyTextures()
    {
        DestroyIfNotNull(headerTex);
        DestroyIfNotNull(chatAreaTex);
        DestroyIfNotNull(playerBubbleTex);
        DestroyIfNotNull(npcBubbleTex);
        DestroyIfNotNull(inputBarTex);
        DestroyIfNotNull(sendButtonTex);
        DestroyIfNotNull(errorBubbleTex);
        DestroyIfNotNull(inputFieldTex);
        DestroyIfNotNull(phoneBezelTex);
        DestroyIfNotNull(phoneScreenTex);
        DestroyIfNotNull(notchTex);
        DestroyIfNotNull(cafeteriaBgTex);
        DestroyIfNotNull(blurOverlayTex);
        DestroyIfNotNull(vignetteTex);
        DestroyIfNotNull(homeBarTex);
    }

    static void DestroyIfNotNull(Texture2D tex)
    {
        if (tex != null)
            Destroy(tex);
    }
}
