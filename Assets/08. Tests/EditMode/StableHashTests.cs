using NUnit.Framework;
using FiveMinuteHero.World;

namespace FiveMinuteHero.Tests
{
    // StableHash 계산을 MonoBehaviour 없이 확인하는 EditMode 테스트.
    public class StableHashTests
    {
        // 예시: 이름은 "무엇을_조건_기대" 형태로 짓는다.
        // 검증 내용은 사용자가 채운다. 지금은 틀이 실행되는지만 본다.
        [Test]
        public void Compute_SameInput_ReturnsSameHash()
        {
            // 준비(Arrange) → 실행(Act) → 확인(Assert) 순서로 채운다.
            Assert.Pass("예시 테스트: 검증 내용은 아직 비어 있음");
        }
    }
}
