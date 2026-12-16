using System.Collections.Generic;
using FiveMinuteHero.Stages;
using UnityEngine;
using UnityEngine.Pool;

namespace FiveMinuteHero.World
{
    // 끝없는 맵에서 카메라 주변 칸에만 장식을 놓는다. 화면 밖으로 나간 칸의 장식은 풀에 돌려놓는다.
    // 칸마다 무엇을 어디에 놓을지는 난수가 아니라 (판 시드, 칸 번호, 용도 번호) 해시로 정하므로, 떠났다 돌아와도 같은 장식이 같은 자리에 온다.
    // 판 시드는 밖(Bootstrap)이 SetSeed로 넣는다. 장식은 콜라이더가 없어 통과한다.
    public class PropPlacer : MonoBehaviour
    {
        // 같은 칸에서 서로 다른 값을 뽑으려고 해시에 섞는 용도 번호. 값이 겹치면 종류와 위치가 같은 해시에서 나와 묶여 버린다.
        private const uint PurposeKind = 0;    // 무엇을 놓을지(표 Pick)
        private const uint PurposeOffsetX = 1; // 칸 안 x 위치
        private const uint PurposeOffsetY = 2; // 칸 안 y 위치
        // 화면에 걸친 칸 바깥으로 사방에 더 둘 칸 수. 장식 원점이 발이라 그림이 위로 솟아도 한 칸(4유닛)이면 화면 밖에서 놓인다.
        private const int MarginCells = 1;

        [SerializeField] private Camera _camera;
        [SerializeField] private StageData _stageData; // 장식 표(PropTable)를 여기서 읽는다

        // 지금 놓여 있는 장식. 칸 번호로 찾아서, 칸이 화면 밖으로 나가면 반납한다.
        private readonly Dictionary<Vector2Int, GameObject> _placed = new Dictionary<Vector2Int, GameObject>();
        // 프리팹 → 풀. 표가 고른 프리팹으로 어느 풀에서 꺼낼지 찾는다.
        private readonly Dictionary<GameObject, ObjectPool<GameObject>> _poolByPrefab = new Dictionary<GameObject, ObjectPool<GameObject>>();
        // 장식 인스턴스 → 풀. 장식은 자기 종류를 모르므로, 반납할 때 어느 풀로 보낼지 만든 쪽이 기억한다(EnemySpawner와 같은 방식).
        private readonly Dictionary<GameObject, ObjectPool<GameObject>> _poolByInstance = new Dictionary<GameObject, ObjectPool<GameObject>>();

        private PlacementTable _table;
        private float _cellSize;
        // 지난번에 처리한 칸 범위. 처음엔 빈 사각형이라 첫 프레임에는 화면의 모든 칸이 "새로 들어온 칸"이 된다.
        private RectInt _lastRange;
        private uint _seed;
        private bool _hasSeed; // Start에서 시드를 받았는지 확인한다(0도 올바른 시드라 값으로는 구분할 수 없다)

        // 같은 시드면 같은 맵이 나온다. Bootstrap이 Awake에서 부른다(이 컴포넌트의 Start·LateUpdate보다 먼저).
        // StableHash는 uint를 받는다. 음수 int도 비트를 그대로 uint로 읽어서, 서로 다른 시드가 겹치지 않는다.
        public void SetSeed(int seed)
        {
            _seed = unchecked((uint)seed);
            _hasSeed = true;
        }

        private void Start()
        {
            if (!_hasSeed || _camera == null || _stageData == null || _stageData.PropTable == null)
            {
                Debug.LogError("PropPlacer: 시드를 받지 못했거나 Camera·StageData·PropTable이 비어 있습니다. 씬의 Bootstrap 연결과 StageData를 확인하세요.", this);
                // 꺼 두면 LateUpdate가 돌지 않아 null 참조 에러가 매 프레임 쌓이지 않는다.
                enabled = false;
                return;
            }

            _table = _stageData.PropTable;
            _cellSize = _table.CellSize;

            // 1을 넘으면 뒤쪽 항목이 적힌 확률보다 적게 나온다. 배치는 되므로 끄지 않고 알리기만 한다.
            if (_table.TotalChance > 1f)
            {
                Debug.LogError($"PropPlacer: {_table.name}의 확률 합이 1을 넘습니다({_table.TotalChance}).", this);
            }

            CreatePools();
        }

        // 카메라가 움직인 뒤(LateUpdate)에 범위를 본다. Update에서 보면 이번 프레임 카메라 이동 전 위치로 계산해 한 프레임 늦다.
        private void LateUpdate()
        {
            RectInt range = GetVisibleCellRange();
            // 칸 하나가 4유닛이라 대부분의 프레임은 범위가 그대로다. 그때는 아무것도 하지 않는다.
            if (range.Equals(_lastRange))
            {
                return;
            }

            // 먼저 반납해야, 같은 프레임에 들어온 칸이 방금 반납된 장식을 다시 꺼내 쓸 수 있다(풀이 덜 커진다).
            ReleaseLeftCells(range);
            PlaceEnteredCells(range);
            _lastRange = range;
        }

        // 카메라 화면이 걸친 칸 범위에 사방 한 칸 여백을 더해 돌려준다.
        // - 칸 번호 = Mathf.FloorToInt(월드 위치 / _cellSize). 음수 쪽도 내림이어야 -0.5가 0번이 아니라 -1번 칸이 된다.
        // - 화면 크기는 기기 화면비마다 달라서 _camera.orthographicSize와 _camera.aspect로 계산한다(InfiniteFloor.UpdateSize 참고).
        // - 반환하는 RectInt: xMin·yMin = 가장 왼쪽 아래 칸 번호(포함), xMax·yMax = 가장 오른쪽 위 칸 번호 + 1(미포함).
        //   RectInt.Contains와 아래 for 문(< xMax)이 max를 미포함으로 다루기 때문이다.
        private RectInt GetVisibleCellRange()
        {
            // orthographicSize는 화면 세로의 절반(유닛)이다. 가로 절반은 화면비(가로/세로)를 곱해 얻는다.
            float halfHeight = _camera.orthographicSize;
            float halfWidth = halfHeight * _camera.aspect;
            Vector2 center = _camera.transform.position;

            // 화면 네 변의 월드 좌표가 들어 있는 칸 번호. 가장자리에 반만 걸친 칸도 포함된다.
            // 여기에 여백 칸을 더해, 장식이 화면 밖 한 칸 거리에서 미리 놓이게 한다(가장자리에서 갑자기 나타나지 않게).
            int xMin = Mathf.FloorToInt((center.x - halfWidth) / _cellSize) - MarginCells;
            int yMin = Mathf.FloorToInt((center.y - halfHeight) / _cellSize) - MarginCells;
            int xMaxInclusive = Mathf.FloorToInt((center.x + halfWidth) / _cellSize) + MarginCells;
            int yMaxInclusive = Mathf.FloorToInt((center.y + halfHeight) / _cellSize) + MarginCells;

            // RectInt는 (시작 x, 시작 y, 너비, 높이)로 만든다. 마지막 칸까지 포함하려면 너비 = 끝 - 시작 + 1이다.
            // 그러면 xMax = xMin + 너비 = 마지막 칸 + 1이 되어, 주석에 적은 "max 미포함"과 맞는다.
            return new RectInt(xMin, yMin, xMaxInclusive - xMin + 1, yMaxInclusive - yMin + 1);
        }

        // 지난 범위에는 있었는데 새 범위에는 없는 칸의 장식을 풀에 돌려놓는다.
        private void ReleaseLeftCells(RectInt range)
        {
            for (int x = _lastRange.xMin; x < _lastRange.xMax; x++)
            {
                for (int y = _lastRange.yMin; y < _lastRange.yMax; y++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    if (range.Contains(cell))
                    {
                        continue;
                    }

                    // 표가 "없음"을 고른 칸은 기록이 없다.
                    if (_placed.TryGetValue(cell, out GameObject prop))
                    {
                        _poolByInstance[prop].Release(prop);
                        _placed.Remove(cell);
                    }
                }
            }
        }

        // 새 범위에는 있는데 지난 범위에는 없던 칸에 장식을 놓는다.
        private void PlaceEnteredCells(RectInt range)
        {
            for (int x = range.xMin; x < range.xMax; x++)
            {
                for (int y = range.yMin; y < range.yMax; y++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    if (!_lastRange.Contains(cell))
                    {
                        TryPlace(cell);
                    }
                }
            }
        }

        // 칸 해시로 무엇을 놓을지 고르고, 놓을 것이 있으면 칸 안의 해시 위치에 꺼내 놓는다.
        private void TryPlace(Vector2Int cell)
        {
            GameObject prefab = _table.Pick(StableHash.ToRoll(StableHash.Compute(_seed, cell.x, cell.y, PurposeKind)));
            if (prefab == null)
            {
                return; // 이 칸은 비움
            }

            // 칸 왼쪽 아래 모서리 + [0, 셀 크기) 만큼. 원점이 발이라 발이 칸 안에 온다.
            float offsetX = (float)StableHash.ToRoll(StableHash.Compute(_seed, cell.x, cell.y, PurposeOffsetX)) * _cellSize;
            float offsetY = (float)StableHash.ToRoll(StableHash.Compute(_seed, cell.x, cell.y, PurposeOffsetY)) * _cellSize;
            Vector3 position = new Vector3(cell.x * _cellSize + offsetX, cell.y * _cellSize + offsetY, 0f);

            GameObject prop = _poolByPrefab[prefab].Get();
            prop.transform.position = position;
            prop.SetActive(true);
            _placed.Add(cell, prop);
        }

        // 표에 있는 프리팹마다 풀을 하나씩 만든다. 같은 프리팹이 표에 두 번 있으면 풀은 하나만 만든다.
        private void CreatePools()
        {
            IReadOnlyList<PlacementTable.Entry> entries = _table.Entries;
            for (int i = 0; i < entries.Count; i++)
            {
                GameObject prefab = entries[i].Prefab;
                if (prefab == null)
                {
                    // Pick이 null을 "없음"으로 돌려주므로, 빈 칸은 그 확률만큼 아무것도 안 놓는 것과 같다. 데이터 실수라 알린다.
                    Debug.LogError($"PropPlacer: {_table.name}의 {i}번 항목에 프리팹이 비어 있습니다.", this);
                    continue;
                }

                if (!_poolByPrefab.ContainsKey(prefab))
                {
                    _poolByPrefab.Add(prefab, CreatePool(prefab));
                }
            }
        }

        private ObjectPool<GameObject> CreatePool(GameObject prefab)
        {
            // createFunc 안에서 "이 풀"을 기록해야 하는데, 풀은 생성자가 끝나야 생긴다.
            // 람다는 변수 자체를 잡으므로, 먼저 변수를 선언해 두면 나중에 Get이 createFunc를 부를 때는 이미 풀이 들어 있다.
            ObjectPool<GameObject> pool = null;
            pool = new ObjectPool<GameObject>(
                createFunc: () => CreateProp(prefab, pool),
                actionOnRelease: prop => prop.SetActive(false),
                // 같은 장식을 두 번 반납하면 에디터에서 에러로 잡는다. 검사가 풀 크기만큼 순회하므로 빌드에서는 끈다.
                collectionCheck: Application.isEditor);
            return pool;
        }

        // 풀이 비어 있을 때만 불린다. 꺼 둔 채 만들어, 새 장식과 재사용 장식이 꺼낼 때 같은 흐름(옮기고 → 켜기)을 탄다.
        private GameObject CreateProp(GameObject prefab, ObjectPool<GameObject> pool)
        {
            GameObject prop = Instantiate(prefab, transform);
            prop.SetActive(false);
            _poolByInstance.Add(prop, pool);
            return prop;
        }
    }
}
