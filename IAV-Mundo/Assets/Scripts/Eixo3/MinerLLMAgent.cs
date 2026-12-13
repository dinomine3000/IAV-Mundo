using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

public class MinerLLMAgent : MonoBehaviour
{
    public string apiUrl = "http://localhost:11434/api/chat";
    public string modelName = "llama3.2:3b";

    public AgentConfigV2 agentConfig;

    public int windowSize = 10;

    public bool validateAgainstDeclaredTools = true;

    public bool askForSpeechAfterTools = true;

    private TMP_Text agentReplyText;
    private readonly List<ChatMessage> history = new();
    private readonly Dictionary<string, Action<JObject>> handlers = new();
    private readonly Dictionary<string, Func<bool>> conditions = new();

    private MinerAffinity affinity;
    private bool waiting;

    public void RegisterTool(string name, Action<JObject> handler, Func<bool> isAvailable = null)
    {
        handlers[name] = handler;
        if (isAvailable != null) conditions[name] = isAvailable;
    }

    private bool IsAvailable(string toolName)
    {
        return !conditions.TryGetValue(toolName, out var condition) || condition();
    }

    private void Awake()
    {
        affinity = GetComponent<MinerAffinity>();
        FindReplyText();
    }
    private void FindReplyText()
    {
        if (agentReplyText != null) return;
        var go = GameObject.FindWithTag("AgentAnswer");
        if (go != null) agentReplyText = go.GetComponent<TMP_Text>();
    }

    public void Talk(string message)
    {
        //Ignorar mensagens enviadas enquanto a anterior ainda espera resposta.
        if (waiting) return;

        FindReplyText();
        if (agentReplyText != null) agentReplyText.text = "<a pensar...>";
        StartCoroutine(SendToLLM(message));
    }

    private IEnumerator SendToLLM(string userMessage)
    {
        if (agentConfig == null)
        {
            if (agentReplyText != null) agentReplyText.text = "AgentConfig não atribuído.";
            yield break;
        }

        waiting = true;
        history.Add(new ChatMessage { role = "user", content = userMessage });
        TrimHistory();

        string responseText = null;
        yield return PostJson(BuildRequestJson(includeTools: true, extraMessages: null), t => responseText = t);

        if (responseText == null)
        {
            if (agentReplyText != null) agentReplyText.text = agentConfig.DefaultErrorAnswer;
            history.RemoveAt(history.Count - 1);
            waiting = false;
            yield break;
        }

        JObject resp;
        try { resp = JObject.Parse(responseText); }
        catch (Exception e) { Debug.LogError($"JSON parse: {e.Message}"); waiting = false; yield break; }

        var message = resp["message"] as JObject;
        if (message == null) { waiting = false; yield break; }

        string spoken = message["content"]?.ToString();

        var toolCalls = message["tool_calls"] as JArray;
        List<string> toolResults = toolCalls != null ? ExecuteToolCalls(toolCalls) : null;

        if (string.IsNullOrWhiteSpace(spoken) && toolCalls != null && askForSpeechAfterTools)
        {
            var extra = new JArray
            {
                new JObject { ["role"] = "assistant", ["content"] = "", ["tool_calls"] = toolCalls.DeepClone() },
            };
            foreach (string result in toolResults)
                extra.Add(new JObject { ["role"] = "tool", ["content"] = result });

            string followUpText = null;
            yield return PostJson(BuildRequestJson(includeTools: false, extraMessages: extra), t => followUpText = t);
            if (followUpText != null)
            {
                try { spoken = JObject.Parse(followUpText)["message"]?["content"]?.ToString(); }
                catch (Exception e) { Debug.LogError($"JSON parse: {e.Message}"); }
            }
        }

        if (string.IsNullOrWhiteSpace(spoken)) spoken = "...";
        if (agentReplyText != null) agentReplyText.text = spoken;
        history.Add(new ChatMessage { role = "assistant", content = spoken });
        TrimHistory();

        waiting = false;
    }

    private List<string> ExecuteToolCalls(JArray toolCalls)
    {
        var results = new List<string>();
        foreach (var call in toolCalls)
        {
            var fn = call["function"] as JObject;
            string toolName = fn?["name"]?.ToString()?.Trim();
            if (string.IsNullOrEmpty(toolName)) { results.Add("Ação inválida. Não aconteceu nada."); continue; }

            if (validateAgainstDeclaredTools && !agentConfig.IsDeclared(toolName))
            {
                Debug.LogWarning($"Tool rejeitada (não declarada no AgentConfig): '{toolName}'");
                results.Add($"A ação {toolName} não existe. Não aconteceu nada.");
                continue;
            }

            if (!IsAvailable(toolName))
            {
                Debug.LogWarning($"Tool rejeitada (indisponível neste momento): '{toolName}'");
                results.Add($"Não podes fazer {toolName} agora. Não aconteceu nada.");
                continue;
            }

            if (!handlers.TryGetValue(toolName, out var handler))
            {
                Debug.LogWarning($"Tool sem handler registado: '{toolName}'");
                results.Add("Não aconteceu nada.");
                continue;
            }

            var arguments = (fn["arguments"] as JObject) ?? new JObject();
            Debug.Log($"Tool call: {toolName} args={arguments.ToString(Formatting.None)}");

            try
            {
                handler(arguments);
                results.Add("Feito.");
            }
            catch (Exception e)
            {
                Debug.LogError($"Handler '{toolName}' falhou: {e.Message}");
                results.Add("Correu mal. Não aconteceu nada.");
            }
        }
        return results;
    }

    private IEnumerator PostJson(string requestJson, Action<string> onSuccess)
    {
        using var http = new UnityWebRequest(apiUrl, "POST");
        http.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(requestJson));
        http.downloadHandler = new DownloadHandlerBuffer();
        http.SetRequestHeader("Content-Type", "application/json");

        yield return http.SendWebRequest();

        if (http.result != UnityWebRequest.Result.Success)
        {
            Debug.LogWarning($"LLM error: {http.error}\n{http.downloadHandler?.text}");
            yield break;
        }
        onSuccess(http.downloadHandler.text);
    }

    private string BuildRequestJson(bool includeTools, JArray extraMessages)
    {
        var messages = new JArray
        {
            new JObject { ["role"] = "system",  ["content"] = BuildSystemPrompt() },
        };
        foreach (var m in history)
            messages.Add(new JObject { ["role"] = m.role, ["content"] = m.content });
        if (extraMessages != null)
            foreach (var m in extraMessages) messages.Add(m);

        var req = new JObject
        {
            ["model"]    = modelName,
            ["stream"]   = false,
            ["messages"] = messages,
        };

        if (includeTools)
        {
            var tools = new JArray();
            foreach (var t in agentConfig.Tools)
                if (IsAvailable(t.name))
                    tools.Add(t.ToToolJson());
            Debug.Log($"Tools enviadas: {tools.Count} " +
                      $"(humor: {(affinity != null ? MinerAffinity.MoodLabel(affinity.Mood) : "-")})");
            req["tools"] = tools;
        }
        return req.ToString(Formatting.None);
    }

    private string BuildSystemPrompt()
    {
        var sb = new StringBuilder();
        sb.AppendLine(agentConfig.ContextPrompt);
        sb.AppendLine();
        sb.AppendLine(agentConfig.AnswerGuideline);

        // Para o LLM saber a opinião atual para decidir se pode soltar o cão ou abrir a mina. 
        // As regras estão no ContextPrompt.
        if (affinity != null)
        {
            sb.AppendLine();
            sb.AppendLine($"A tua opinião atual sobre o jogador: {MinerAffinity.MoodLabel(affinity.Mood)} " +
                          $"({affinity.Value:0}, numa escala de -100 a 100).");
        }
        return sb.ToString();
    }

    private void TrimHistory()
    {
        while (history.Count > windowSize)
            history.RemoveAt(0);
    }
}
