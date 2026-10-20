using System;
using System.Collections.Generic;

namespace FactoryEscape.Voice
{
    // 음성 재생 버퍼 길이를 네트워크 흔들림에 맞춰 정한다. WebRTC NetEQ의 DelayManager(UnderrunOptimizer) 방식을 따른다.
    //   1. 최근 2초 동안 가장 빨리 온 조각을 기준으로 각 조각이 얼마나 늦었는지(상대 지연) 잰다.
    //      보낸 PC와 받는 PC의 시계 차이는 이 뺄셈에서 지워진다.
    //   2. 0.5초마다 그 구간에서 가장 늦은 상대 지연을 20 ms 칸 히스토그램에 넣고, 오래된 기록은 조금씩 잊는다.
    //   3. 히스토그램의 95% 지점을 목표 지연으로 쓴다. 가끔 튀는 늦은 조각 하나로 버퍼가 커지지 않는다.
    public sealed class PlayoutDelayEstimator
    {
        private const double HistorySeconds = 2.0;
        private const double ResampleSeconds = 0.5;
        private const double BucketSeconds = 0.02;
        private const int BucketCount = 100;
        private const double Quantile = 0.95;
        private const double ForgetFactor = 0.983;

        // 처음 몇 번은 빨리 배우도록 잊는 비율을 크게 시작한다(WebRTC start_forget_weight).
        private const double StartForgetWeight = 2.0;

        private readonly Queue<(double Arrival, double Transit)> _history =
            new Queue<(double Arrival, double Transit)>();
        private readonly double[] _histogram = new double[BucketCount];
        private int _addedCount;
        private double _intervalStart = double.NaN;
        private double _intervalMaxDelay;

        public double TargetDelaySeconds { get; private set; }

        // 첫 0.5초가 지나 히스토그램에 값이 들어가기 전에는 목표 지연을 믿을 수 없다.
        public bool HasEstimate => _addedCount > 0;

        // arrival·sent는 초 단위 시각이다. 두 값의 기준 시계가 달라도 된다.
        public void OnPacket(double arrival, double sent)
        {
            double transit = arrival - sent;
            _history.Enqueue((arrival, transit));
            while (_history.Peek().Arrival < arrival - HistorySeconds)
            {
                _history.Dequeue();
            }

            double fastest = double.MaxValue;
            foreach (var entry in _history)
            {
                fastest = Math.Min(fastest, entry.Transit);
            }

            double relativeDelay = transit - fastest;
            if (double.IsNaN(_intervalStart))
            {
                _intervalStart = arrival;
            }

            _intervalMaxDelay = Math.Max(_intervalMaxDelay, relativeDelay);
            if (arrival - _intervalStart < ResampleSeconds)
            {
                return;
            }

            AddToHistogram(_intervalMaxDelay);
            TargetDelaySeconds = QuantileDelay();
            _intervalStart = arrival;
            _intervalMaxDelay = 0;
        }

        private void AddToHistogram(double delay)
        {
            _addedCount++;
            double forget = Math.Min(
                ForgetFactor,
                1 - StartForgetWeight / (_addedCount + StartForgetWeight)
            );
            for (int i = 0; i < BucketCount; i++)
            {
                _histogram[i] *= forget;
            }

            int bucket = Math.Min((int)(delay / BucketSeconds), BucketCount - 1);
            _histogram[bucket] += 1 - forget;
        }

        private double QuantileDelay()
        {
            double total = 0;
            foreach (var weight in _histogram)
            {
                total += weight;
            }

            double accumulated = 0;
            for (int i = 0; i < BucketCount; i++)
            {
                accumulated += _histogram[i];
                if (accumulated >= Quantile * total)
                {
                    return (i + 1) * BucketSeconds;
                }
            }

            return BucketCount * BucketSeconds;
        }
    }
}
