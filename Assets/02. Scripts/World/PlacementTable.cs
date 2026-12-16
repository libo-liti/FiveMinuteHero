using System;
using System.Collections.Generic;
using UnityEngine;

namespace FiveMinuteHero.World
{
    // 맵을 칸으로 나눴을 때 "칸 하나에 무엇이 몇 % 확률로 놓이는가" 표. 칸 하나에는 최대 1개만 놓인다.
    // 밀도는 칸 크기와 확률 합으로 함께 정해지므로 두 값을 한 에셋에 둔다(장식 표와 다음 PR의 상자 표가 칸 크기를 따로 가질 수 있다).
    // Pick은 ItemDropTable.Pick과 같은 누적 방식이다. 쓰는 곳이 두 군데뿐이라 공통 클래스로 묶지 않고 복사했다(Rule of Three).
    [CreateAssetMenu(fileName = "PlacementTable", menuName = "FiveMinuteHero/World/Placement Table")]
    public class PlacementTable : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            [SerializeField] private GameObject _prefab;
            [Tooltip("칸 하나에 이 프리팹이 놓일 확률(0~1). 표 전체 합은 1 이하여야 하고, 1에서 모자란 만큼이 '없음'이다.")]
            [SerializeField, Range(0f, 1f)] private float _chance;

            public GameObject Prefab => _prefab;
            public float Chance => _chance;
        }

        [Tooltip("칸 한 변의 길이(유닛). 위치를 이 값으로 나눠 내림하면 칸 번호가 된다.")]
        [SerializeField, Min(0.01f)] private float _cellSize = 4f;
        [SerializeField] private Entry[] _entries = new Entry[0];

        public float CellSize => _cellSize;
        // 쓰는 쪽(PropPlacer)이 프리팹마다 풀을 만들 때 읽는다.
        // 배열 그대로 내주면 밖에서 항목을 바꿔 끼울 수 있어서(SO 원본 수정) 읽기 전용으로 내준다.
        public IReadOnlyList<Entry> Entries => _entries;

        // 확률 합. 1을 넘으면 뒤쪽 항목이 표에 적힌 확률보다 적게 나온다. 쓰는 쪽이 시작할 때 검사한다.
        public float TotalChance
        {
            get
            {
                float total = 0f;
                foreach (Entry entry in _entries)
                {
                    total += entry.Chance;
                }
                return total;
            }
        }

        // roll은 [0, 1) 값 하나(칸 해시의 StableHash.ToRoll). 확률을 앞에서부터 쌓아 가며 roll이 들어가는 칸의 프리팹을 돌려주고,
        // 어느 칸에도 없으면 null(이 칸은 비움).
        // 예: 묘비 0.1, 통 0.2 → [0, 0.1)은 묘비, [0.1, 0.3)은 통, 나머지는 없음.
        public GameObject Pick(double roll)
        {
            double cumulative = 0d;
            foreach (Entry entry in _entries)
            {
                cumulative += entry.Chance;
                if (roll < cumulative)
                {
                    return entry.Prefab;
                }
            }

            return null;
        }
    }
}
