using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class NpcChat : MonoBehaviour
{
    const string ApiUrl = "https://api.groq.com/openai/v1/chat/completions";

    [SerializeField] string displayName;
    [SerializeField] string apiKey;
    [SerializeField] string model = "llama-3.3-70b-versatile";
    [SerializeField, TextArea(3, 10)] string persona;
    [SerializeField, TextArea(1, 2)] string mood = "Neutral";
    [SerializeField, TextArea(2, 3)] string situation = "Available in the group chat.";
    [SerializeField] int maxTurns = 10;
    [SerializeField] int maxTokens = 80;
    [SerializeField, TextArea(2, 4)] string brevityInstruction =
        "Keep every reply short: 1-2 sentences maximum. Be direct and only say what is necessary. Do not ramble.";

    const string DefaultBrevityInstruction =
        "Keep every reply short: 1-2 sentences maximum. Be direct and only say what is necessary. Do not ramble.";

    const string GroupChatInstruction =
        "You are in a group chat. Based on your current mood and situation, decide whether to speak. " +
        "Stay silent if you are busy, upset, uninterested, or have nothing useful to add. " +
        "If you reply, start with REPLY: then your message. If you stay silent, respond with exactly: SILENT";

    const string ConversationStyleInstruction =
        "Do not introduce yourself. Do not greet the group unless it fits the moment. " +
        "Jump straight into the conversation. Use first names only — never your last name. " +
        "Never mention or invent people who are not in the group chat member list.";

    readonly List<ChatMessage> history = new List<ChatMessage>();
    readonly StringBuilder log = new StringBuilder();
    string scenarioContext = "";
    string groupMembersLine = "";
    string turnContext = "";
    bool isWaiting;
    bool namesParsed;

    public string FirstName { get; private set; }
    public string LastName { get; private set; }
    public string FullName => string.IsNullOrWhiteSpace(LastName) ? FirstName : FirstName + " " + LastName;

    public string DisplayName
    {
        get
        {
            EnsureNamesParsed();
            return FirstName;
        }
    }

    public string LogText => log.ToString();
    public bool IsWaiting => isWaiting;

    void Awake()
    {
        EnsureNamesParsed();
    }

    void EnsureNamesParsed()
    {
        if (namesParsed)
            return;

        var raw = string.IsNullOrWhiteSpace(displayName) ? gameObject.name : displayName;
        var commaIndex = raw.IndexOf(',');
        if (commaIndex >= 0)
        {
            FirstName = raw.Substring(0, commaIndex).Trim();
            LastName = raw.Substring(commaIndex + 1).Trim();
        }
        else
        {
            var parts = raw.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            FirstName = parts.Length > 0 ? parts[0] : raw;
            LastName = parts.Length > 1 ? string.Join(" ", parts, 1, parts.Length - 1) : "";
        }

        namesParsed = true;
    }

    public void ApplySharedApiKey(string sharedApiKey)
    {
        if (!string.IsNullOrWhiteSpace(sharedApiKey))
            apiKey = sharedApiKey;
    }

    public void SetMood(string newMood)
    {
        mood = newMood;
    }

    public void SetSituation(string newSituation)
    {
        situation = newSituation;
    }

    public void SetScenarioContext(string context)
    {
        scenarioContext = context ?? "";
    }

    public void AppendScenarioContext(string context)
    {
        if (string.IsNullOrWhiteSpace(context))
            return;
        scenarioContext = string.IsNullOrWhiteSpace(scenarioContext)
            ? context
            : scenarioContext + " " + context;
    }

    public void SetGroupMembers(string membersLine)
    {
        groupMembersLine = membersLine ?? "";
    }

    public void SetHiddenEvidence(string evidence)
    {
        HiddenEvidence = evidence ?? "";
        EvidenceRevealed = false;
    }

    public void ClearHiddenEvidence()
    {
        HiddenEvidence = "";
        EvidenceRevealed = false;
    }

    public string HiddenEvidence { get; private set; } = "";
    public bool EvidenceRevealed { get; private set; }
    public bool HasUnrevealedEvidence =>
        !string.IsNullOrWhiteSpace(HiddenEvidence) && !EvidenceRevealed;

    public void MarkEvidenceRevealed()
    {
        EvidenceRevealed = true;
    }

    public void SubmitMessage(string playerText, bool writeToLocalLog = true,
        Action<string> onReply = null, Action onSkipped = null, Action<string> onError = null,
        string messageTurnContext = null)
    {
        var text = playerText.Trim();
        if (text.Length == 0 || isWaiting)
            return;

        if (writeToLocalLog)
            AppendLog("You: " + text);

        isWaiting = true;
        SendMessage(text, messageTurnContext,
            reply =>
            {
                isWaiting = false;
                if (writeToLocalLog)
                    AppendLog(FirstName + ": " + reply);
                onReply?.Invoke(reply);
            },
            () =>
            {
                isWaiting = false;
                onSkipped?.Invoke();
            },
            error =>
            {
                isWaiting = false;
                if (writeToLocalLog)
                    AppendLog("Error: " + error);
                Debug.LogError(error);
                onError?.Invoke(error);
            });
    }

    void AppendLog(string line)
    {
        log.AppendLine(line);
    }

    public void RecordPlayerMessage(string playerText)
    {
        var text = playerText.Trim();
        if (text.Length == 0)
            return;

        history.Add(new ChatMessage { role = "user", content = text });
        TrimHistory();
    }

    public void SendMessage(string userMessage, string messageTurnContext,
        Action<string> onSuccess, Action onSkipped = null, Action<string> onError = null)
    {
        turnContext = messageTurnContext ?? "";
        history.Add(new ChatMessage { role = "user", content = userMessage });
        TrimHistory();
        StartCoroutine(SendMessageCoroutine(
            onSuccess,
            onSkipped,
            error =>
            {
                turnContext = "";
                if (history.Count > 0 && history[history.Count - 1].role == "user")
                    history.RemoveAt(history.Count - 1);
                onError?.Invoke(error);
            }));
    }

    ChatMessage[] BuildMessages()
    {
        EnsureNamesParsed();

        var systemContent = new StringBuilder();
        systemContent.AppendLine(persona);
        systemContent.AppendLine();
        systemContent.AppendLine("Your first name is " + FirstName + ".");
        if (!string.IsNullOrWhiteSpace(groupMembersLine))
        {
            systemContent.AppendLine(
                "Group chat members (ONLY these people exist — never mention or invent anyone else): " +
                groupMembersLine + ".");
        }
        systemContent.AppendLine("Current mood: " + mood);
        systemContent.AppendLine("Current situation: " + situation);
        if (!string.IsNullOrWhiteSpace(scenarioContext))
        {
            systemContent.AppendLine();
            systemContent.AppendLine(scenarioContext);
        }
        if (!string.IsNullOrWhiteSpace(turnContext))
        {
            systemContent.AppendLine();
            systemContent.AppendLine(turnContext);
        }
        systemContent.AppendLine();
        systemContent.AppendLine(ConversationStyleInstruction);
        systemContent.AppendLine();
        systemContent.AppendLine(GroupChatInstruction);
        systemContent.AppendLine();
        systemContent.AppendLine(GetBrevityInstruction());

        var messages = new ChatMessage[1 + history.Count];
        messages[0] = new ChatMessage { role = "system", content = systemContent.ToString() };
        for (var i = 0; i < history.Count; i++)
            messages[i + 1] = history[i];
        return messages;
    }

    void TrimHistory()
    {
        var maxMessages = maxTurns * 2;
        if (history.Count <= maxMessages)
            return;
        history.RemoveRange(0, history.Count - maxMessages);
    }

    string GetBrevityInstruction()
    {
        return string.IsNullOrWhiteSpace(brevityInstruction)
            ? DefaultBrevityInstruction
            : brevityInstruction;
    }

    static bool TryParseNpcResponse(string raw, out bool shouldReply, out string message)
    {
        shouldReply = false;
        message = "";

        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var trimmed = raw.Trim().Trim('"');
        if (trimmed.Equals("SILENT", StringComparison.OrdinalIgnoreCase))
            return true;

        if (trimmed.StartsWith("SILENT", StringComparison.OrdinalIgnoreCase))
        {
            var rest = trimmed.Substring(6).Trim().Trim(':').Trim();
            if (rest.Length == 0)
            {
                shouldReply = false;
                return true;
            }
        }

        shouldReply = true;
        if (trimmed.StartsWith("REPLY:", StringComparison.OrdinalIgnoreCase))
            message = trimmed.Substring(6).Trim();
        else
            message = trimmed;

        return true;
    }

    IEnumerator SendMessageCoroutine(Action<string> onSuccess, Action onSkipped, Action<string> onError)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            turnContext = "";
            onError?.Invoke("API key is not set.");
            yield break;
        }

        var requestBody = new ChatRequest
        {
            model = model,
            messages = BuildMessages(),
            max_tokens = maxTokens
        };

        var json = JsonUtility.ToJson(requestBody);
        var bodyRaw = Encoding.UTF8.GetBytes(json);

        using var request = new UnityWebRequest(ApiUrl, "POST");
        request.uploadHandler = new UploadHandlerRaw(bodyRaw);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        request.SetRequestHeader("Authorization", "Bearer " + apiKey);

        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            turnContext = "";
            onError?.Invoke(request.error + ": " + request.downloadHandler.text);
            yield break;
        }

        var response = JsonUtility.FromJson<ChatResponse>(request.downloadHandler.text);
        if (response?.choices == null || response.choices.Length == 0 ||
            response.choices[0].message == null)
        {
            turnContext = "";
            onError?.Invoke("No response choices returned.");
            yield break;
        }

        var raw = response.choices[0].message.content;
        if (!TryParseNpcResponse(raw, out var shouldReply, out var message))
        {
            turnContext = "";
            onError?.Invoke("Could not parse NPC response.");
            yield break;
        }

        if (!shouldReply)
        {
            turnContext = "";
            onSkipped?.Invoke();
            yield break;
        }

        history.Add(new ChatMessage { role = "assistant", content = message });
        TrimHistory();
        turnContext = "";
        onSuccess?.Invoke(message);
    }

    [Serializable]
    class ChatRequest
    {
        public string model;
        public ChatMessage[] messages;
        public int max_tokens;
    }

    [Serializable]
    class ChatMessage
    {
        public string role;
        public string content;
    }

    [Serializable]
    class ChatResponse
    {
        public ChatChoice[] choices;
    }

    [Serializable]
    class ChatChoice
    {
        public ChatMessage message;
    }
}
