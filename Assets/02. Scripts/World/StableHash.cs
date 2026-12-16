namespace FiveMinuteHero.World
{
    // 같은 입력이면 앱을 다시 켜도, 기기가 달라도 항상 같은 값을 내는 정수 해시.
    // System.HashCode는 프로세스마다 랜덤 시드가 달라 앱을 다시 켜면 결과가 바뀌므로, 시드로 맵을 재현해야 하는 배치에는 쓰지 않는다.
    // 곱셈·형변환의 uint 넘침은 의도한 동작이라(2의 32제곱으로 도는 나머지) unchecked로 명시한다.
    public static class StableHash
    {
        private const double UintRange = 4294967296.0; // 2의 32제곱 = uint 최댓값 + 1

        // 판 시드·칸 번호·용도 번호를 하나씩 섞을 때마다 다시 Mix한다.
        // 더하기로 합치면 (2, 3)과 (3, 2)가 같아지지만, 사슬로 엮으면 값과 순서가 모두 결과에 반영된다.
        // 음수 칸 번호는 비트를 그대로 uint로 읽으므로 서로 다른 int가 겹치지 않는다.
        public static uint Compute(uint seed, int x, int y, uint purpose)
        {
            uint h = Mix(seed);
            h = Mix(h ^ unchecked((uint)x));
            h = Mix(h ^ unchecked((uint)y));
            h = Mix(h ^ purpose);
            return h;
        }

        // 해시 값을 [0, 1) 범위로 바꾼다. ItemDropTable.Pick 같은 확률표에 그대로 넣을 수 있다.
        // 최댓값이 아니라 최댓값 + 1로 나눠야 1이 나오지 않고, .0으로 정수 나눗셈을 피한다.
        public static double ToRoll(uint hash)
        {
            return hash / UintRange;
        }

        // lowbias32 (Chris Wellons, https://nullprogram.com/blog/2018/07/31/)
        // 홀수 곱셈은 아래 비트를 위로, 시프트+XOR은 위 비트를 아래로 섞는다. 번갈아 하면 입력 1비트 차이가 결과 전체로 퍼진다.
        private static uint Mix(uint x)
        {
            unchecked
            {
                x ^= x >> 16;
                x *= 0x7feb352d;
                x ^= x >> 15;
                x *= 0x846ca68b;
                x ^= x >> 16;
                return x;
            }
        }
    }
}