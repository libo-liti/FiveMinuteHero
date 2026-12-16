using NUnit.Framework;
using FiveMinuteHero.World;

namespace FiveMinuteHero.Tests
{
    // StableHash 계산을 MonoBehaviour 없이 확인하는 EditMode 테스트.
    public class StableHashTests
    {
        // 기대값은 lowbias32 원본(C)으로 따로 계산한 값이다. 내 코드로 뽑은 값을 쓰면 옮겨 적은 실수도 정답이 되기 때문이다.
        // 이 값이 바뀌면 같은 시드로 같은 맵을 재현할 수 없으므로, Mix나 Compute를 고친 뒤 실패하면 의도한 변경인지 먼저 확인한다.
        [Test]
        public void Compute_KnownInput_MatchesReferenceValue()
        {
            Assert.AreEqual(2877974829u, StableHash.Compute(1, 2, 3, 0));
            Assert.AreEqual(534702251u, StableHash.Compute(12345, -1, -1, 2)); // 음수 칸 번호
        }
    }
}
