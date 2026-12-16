using FiveMinuteHero.Enemies;
using FiveMinuteHero.Items;
using FiveMinuteHero.Pickups;
using FiveMinuteHero.Player;
using FiveMinuteHero.Upgrades;
using FiveMinuteHero.Weapons;
using FiveMinuteHero.World;
using UnityEngine;

namespace FiveMinuteHero.Flow
{
    // 씬마다 하나. 런타임 스탯을 SO로 만들고, 필요한 컴포넌트에 Init으로 넘긴다(방식 B: 수동 주입).
    // 다른 컴포넌트의 Awake보다 먼저 돌도록 실행 순서를 앞당긴다. Unity는 서로 다른 오브젝트의 Awake 순서를 보장하지 않는다.
    //
    // 주입받는 쪽 규칙:
    // 1. Init이 생성자 역할이다. 주입받은 값으로 하는 초기화는 전부 Init에서 한다.
    // 2. Awake는 자기 컴포넌트 캐싱만 하고, Init이 넣은 값을 덮어쓰지 않는다.
    // 3. Init은 Awake보다 먼저 올 수 있으니, Init 안에서 Awake가 캐싱하는 필드를 쓰지 않는다.
    // 4. Start에서 Init을 받았는지 확인하고, 못 받았으면 Debug.LogError(this)로 알린다.
    [DefaultExecutionOrder(-100)]
    public class Bootstrap : MonoBehaviour
    {
        [SerializeField] private PlayerStats _playerStats;
        [SerializeField] private PlayerMovement _playerMovement;
        [SerializeField] private PlayerHealth _playerHealth;
        [SerializeField] private PlayerExperience _playerExperience;
        [SerializeField] private GameSession _gameSession;
        [SerializeField] private LevelUpController _levelUpController;

        // 판을 시작할 때 가진 무기. 씬마다 다르게 둘 수 있다(Benchmark는 레벨업이 없어 후반 최대 부하를 재려고 무기 3종을 처음부터 가진다).
        [SerializeField] private WeaponData[] _startingWeapons;
        [SerializeField] private Transform _weaponMount;       // 무기를 붙일 플레이어 자식(몸 높이)
        [SerializeField] private EnemyRegistry _enemyRegistry; // 무기가 적을 찾을 때 쓴다. 프리팹 무기도 받을 수 있게 Init으로 넘긴다
        [SerializeField] private StageRunner _stageRunner;     // Main에만 있다. Benchmark는 비워 둔다
        [SerializeField] private EnemySpawner _enemySpawner;   // StageRunner에 웨이브 대상으로 넘긴다. Benchmark는 비워 둔다(유지 모드는 BenchmarkRunner가 직접 다룬다)
        [SerializeField] private PlayerItemCollector _itemCollector; // 플레이어 프리팹에 있어 두 씬 모두 연결한다
        [SerializeField] private GemDropper _gemDropper;             // 자석 아이템의 대상. IGemAttractor로만 넘긴다
        [SerializeField] private PropPlacer _propPlacer;             // Main에만 있다. Benchmark는 비워 둔다(장식이 측정 조건을 바꾸지 않게)

        private void Awake()
        {
            // 이동·체력·경험치가 같은 객체를 받아야 강화 하나가 세 곳에 함께 반영된다.
            PlayerRuntimeStats playerStats = new PlayerRuntimeStats(_playerStats);

            _playerMovement.Init(playerStats);
            _playerHealth.Init(playerStats);
            _playerExperience.Init(playerStats);

            // 가진 무기 목록. 시작 무기도 판 중간 획득과 같은 Add 경로로 만든다.
            WeaponInventory weapons = new WeaponInventory(_weaponMount, _enemyRegistry);
            foreach (WeaponData weapon in _startingWeapons)
            {
                weapons.Add(weapon);
            }

            // 강화가 바꿀 대상을 모은다.
            UpgradeContext context = new UpgradeContext(playerStats, weapons);

            // Benchmark 씬에는 레벨업이 없어서 비워 둔다. GameSession은 IPauseService·IRunState로 넘겨 컨트롤러가 Restart 등을 모르게 한다.
            if (_levelUpController != null)
            {
                _levelUpController.Init(context, _gameSession, _gameSession);
            }

            // Benchmark 씬에는 판 타이머가 없어서 비워 둔다. GameSession은 IRunEndService로 넘겨 StageRunner가 판 종료 요청만 하게 한다.
            // 스포너는 IWaveTarget으로 넘겨 StageRunner가 웨이브를 넣는 일만 하게 한다.
            if (_stageRunner != null)
            {
                _stageRunner.Init(_gameSession, _enemySpawner);
            }

            // 아이템 효과가 바꿀 대상을 모은다. 수집 창구는 플레이어에 붙어 있어 Benchmark에도 있으므로 두 씬 모두 Init한다(Start의 확인이 에러를 내지 않게).
            // Benchmark에는 아이템을 떨어뜨리는 쪽(ItemDropper)이 없어서 이 창구가 실제로 불리지 않는다.
            ItemContext itemContext = new ItemContext(_playerHealth, _gemDropper);
            _itemCollector.Init(itemContext, _gameSession);

            // 판 시드. 매판 다른 맵이 되도록 기기가 켜진 뒤 지난 밀리초를 쓴다. 전역 난수(UnityEngine.Random)를 쓰지 않아 무기 등의 난수 순서에 영향이 없다.
            // 같은 맵을 다시 보려면(버그 재현 등) 이 로그의 값을 SetSeed에 넣으면 된다.
            if (_propPlacer != null)
            {
                int mapSeed = System.Environment.TickCount;
                Debug.Log($"Bootstrap: 맵 시드 {mapSeed}", this);
                _propPlacer.SetSeed(mapSeed);
            }
        }
    }
}
