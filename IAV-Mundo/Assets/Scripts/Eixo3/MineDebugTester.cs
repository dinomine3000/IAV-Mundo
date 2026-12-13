using UnityEngine;
using UnityEngine.InputSystem;

// SÓ PARA TESTES: escava a mina sem passar pelo LLM nem pela afinidade.
// Anexar ao prefab Miner (ao lado do MineBuilder). Remover antes da entrega final.
//
//   M → mina pequena      N → mina grande
//   (ou: botão direito no componente, no Inspector, durante o Play)
//
// Pode escavar várias vezes (ignora o "mina já existe" do MinerActions).
// A mina é escavada para longe da câmara, como no jogo.
[RequireComponent(typeof(MineBuilder))]
public class MineDebugTester : MonoBehaviour
{
    public Key smallMineKey = Key.M;
    public Key largeMineKey = Key.N;

    private MineBuilder mineBuilder;

    private void Awake()
    {
        mineBuilder = GetComponent<MineBuilder>();
    }

    private void Update()
    {
        if (Keyboard.current == null) return;
        if (Keyboard.current[smallMineKey].wasPressedThisFrame) Build(false);
        if (Keyboard.current[largeMineKey].wasPressedThisFrame) Build(true);
    }

    [ContextMenu("Teste: criar mina pequena")]
    private void BuildSmall() => Build(false);

    [ContextMenu("Teste: criar mina grande")]
    private void BuildLarge() => Build(true);

    private void Build(bool large)
    {
        if (!Application.isPlaying) { Debug.LogWarning("[Teste Mina] Só funciona em Play."); return; }

        // O MineBuilder recebe o mundo no MinerActions.Setup (chamado pelo spawner).
        // Se o teste for feito com um Miner posto à mão na cena, liga-o aqui.
        WorldManager world = FindFirstObjectByType<WorldManager>();
        mineBuilder.Setup(world);

        Transform cam = Camera.main != null ? Camera.main.transform : null;
        Vector3 away = cam != null ? transform.position - cam.position : transform.forward;

        bool ok = mineBuilder.TryBuild(transform.position, away);
        Debug.Log($"[Teste Mina] {(large ? "grande" : "pequena")}: {(ok ? "criada" : "falhou (ver aviso acima)")}");
    }
}
