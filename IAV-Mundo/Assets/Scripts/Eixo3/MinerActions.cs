using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;

public class MinerActions : MonoBehaviour
{
    //public "..." dog; // JumperAgent
    public MineBuilder mineBuilder;

    private MinerLLMAgent agent;
    private MinerAffinity affinity;
    private TMP_Text agentReplyText;
    private Transform player;
    private bool mineBuilt;
    private bool dogChasing;
    private bool blockGiven;

    private void Awake()
    {
        agent = GetComponent<MinerLLMAgent>();
        affinity = GetComponent<MinerAffinity>();
        if (mineBuilder == null) mineBuilder = GetComponent<MineBuilder>();
    }

    private void Start()
    {
        agent.RegisterTool("AlterarOpiniao", HandleChangeOpinion);
        agent.RegisterTool("SoltarCao", HandleReleaseDog, () => affinity.Mood == MinerMood.Hostile && !dogChasing);
        agent.RegisterTool("ChamarCao", HandleCallDog, () => dogChasing);
        agent.RegisterTool("CriarMina", HandleBuildMine, () => affinity.Mood == MinerMood.Friendly && !mineBuilt);
        agent.RegisterTool("OferecerBloco", HandleGiveBlock, () => affinity.Value >= affinity.giftThreshold && !blockGiven);
    }

    // Chamado pelo MinerSpawner depois de criar o mineiro e o cão.
    // ATENCAO: Adicionar o cao nos parametros quando for adicionado à scene
    public void Setup(WorldManager world, Transform playerTransform)
    {
        player = playerTransform;
        //dog = dogAgent;
        if (mineBuilder != null) mineBuilder.Setup(world);
        //if (dog != null) dog.OnGoalReached += HandleGoalReached;
    }

    private void HandleChangeOpinion(JObject args)
    {
        string value = args["mudanca"]?.ToString();
        if (!int.TryParse(value, out int steps))
        {
            Debug.LogWarning($"AlterarOpiniao: valor inválido '{value}'. Ignorado.");
            return;
        }
        affinity.ApplyDelta(Mathf.Clamp(steps, -2, 2));
    }

    // Classe para "soltar" o cao
    private void HandleReleaseDog(JObject args)
    {
        dogChasing = true;
        Debug.Log("SoltarCao: o cão começa a perseguir o jogador.");
        // TODO JumperAgent
    }

    // Classe para o cao "parar" e voltar para a posicao inicial
    private void HandleCallDog(JObject args)
    {
        dogChasing = false;
        Debug.Log("ChamarCao: o cão começa a perseguir o jogador.");
        // TODO JumperAgent
    }

    private void HandleBuildMine(JObject args)
    {
        if (mineBuilt) { Debug.Log("CriarMina: a mina já existe."); return; }

        // Faz o buraco atrás do mineiro, no sentido contrário ao jogador
        Vector3 away = player != null ? transform.position - player.position : transform.forward;

        if (mineBuilder.TryBuild(transform.position, away))
            mineBuilt = true;
    }

    // Oferece um bloco de bedrock: acrescenta-o à hotbar do jogador
    private void HandleGiveBlock(JObject args)
    {
        if (blockGiven) { Debug.Log("OferecerBloco: o bloco foi oferecido."); return; }

        Hotbar hotbar = player.GetComponentInChildren<Hotbar>();

        hotbar.AddItemToSlot(BlockTypes.DIAMOND_ORE);
        blockGiven = true;
    }
}
