using UnityEngine;

public enum MinerMood { Hostile, Neutral, Friendly }

public class MinerAffinity : MonoBehaviour
{
    public float minValue = -100f;
    public float maxValue = 100f;
    public float startValue = 0f;
    public float dislikeThreshold = -60f;
    public float likeThreshold = 60f;
    public float giftThreshold = 35f;
    public float pointsPerStep = 15f;

    public float Value { get; private set; }

    public MinerMood Mood =>
        Value <= dislikeThreshold ? MinerMood.Hostile :
        Value >= likeThreshold ? MinerMood.Friendly :
        MinerMood.Neutral;

    private void Awake()
    {
        Value = Mathf.Clamp(startValue, minValue, maxValue);
    }

    public void ApplyDelta(int steps)
    {
        Value = Mathf.Clamp(Value + steps * pointsPerStep, minValue, maxValue);
        Debug.Log($"[Afinidade] mudanca={steps:+0;-0;0} -> {Value:0} ({MoodLabel(Mood)})");
    }

    public static string MoodLabel(MinerMood mood)
    {
        switch (mood)
        {
            case MinerMood.Hostile: return "Hostil";
            case MinerMood.Friendly: return "Amigo";
            default: return "Desconfiado";
        }
    }
}
