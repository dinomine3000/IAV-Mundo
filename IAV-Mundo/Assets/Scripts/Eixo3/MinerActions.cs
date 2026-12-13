using Newtonsoft.Json.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.LightTransport;

public class MinerActions : MonoBehaviour
{
    public MineBuilder mineBuilder;

    public RavineAgentInference2 dog;
    private CharacterController dogController;

    private WorldManager world;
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
    public void Setup(WorldManager worldManager, Transform playerTransform, RavineAgentInference2 dogAgent)
    {
        world = worldManager;
        player = playerTransform;
        dog = dogAgent;
        if (mineBuilder != null) mineBuilder.Setup(world);

        if (dog != null)
        {
            dogController = dog.GetComponent<CharacterController>();
            dog.targetTransform = player;
            dog.enabled = false;
        }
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
        dog.enabled = true;
        dogChasing = true;
        Debug.Log("SoltarCao: o cão está a perseguir o jogador.");
    }

    // Classe para o cao "parar" e voltar para a posicao inicial
    private void HandleCallDog(JObject args)
    {
        ReturnDogToMiner();
        Debug.Log("ChamarCao: o cão voltou para junto do mineiro.");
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

    private void ReturnDogToMiner()
    {
        dogChasing = false;
        dog.enabled = false; // pára o agente RL

        Vector3 side = transform.position + transform.right * 1.5f;
        Vector3Int column = VoxelWorldQuery.WorldToBlock(side);
        int top = VoxelWorldQuery.GetTopSolidY(world, column.x, column.z);
        float y = top >= 0 ? top + 1f: transform.position.y;

        dogController.enabled = false;
        dog.transform.position = new Vector3(column.x, y, column.z);
        dogController.enabled = true;
    }
}
