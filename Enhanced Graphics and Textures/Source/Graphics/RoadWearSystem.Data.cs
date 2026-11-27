using System;
using Game.Common;
using Game.Net;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;

namespace Advanced_Graphics
{
    // Wear of the city's lanes as the game simulates it (LaneCondition.m_Wear, 0–10), shown in the road wear tab.
    public partial class RoadWearSystem
    {
        private EntityQuery laneWear;
        private float nextWearData;
        private string wearHistogram = "";
        internal int WearLanes { get; private set; } = -1;
        internal float WearAverage { get; private set; }
        internal float WearWorn { get; private set; }

        protected override void OnCreate()
        {
            base.OnCreate();
            laneWear = GetEntityQuery(ComponentType.ReadOnly<LaneCondition>(),
                ComponentType.Exclude<Deleted>(), ComponentType.Exclude<Temp>());
        }

        private void UpdateWearData(bool enabled)
        {
            if (!enabled)
            {
                WearLanes = -1;
                nextWearData = 0f;
                return;
            }
            float now = UnityEngine.Time.unscaledTime;
            if (now < nextWearData) return;
            nextWearData = now + 10f;
            try
            {
                using (var data = laneWear.ToComponentDataArray<LaneCondition>(Allocator.Temp))
                {
                    double sum = 0;
                    int worn = 0;
                    var histogram = new int[10];
                    for (int i = 0; i < data.Length; i++)
                    {
                        float wear = Math.Max(0f, Math.Min(1f, data[i].m_Wear / 10f));
                        sum += wear;
                        if (wear >= 0.5f) worn++;
                        histogram[Math.Min(9, (int)(wear * 10f))]++;
                    }
                    if (Mod.DebugBackendEnabled) wearHistogram = string.Join(" ", histogram);
                    WearLanes = data.Length;
                    WearAverage = data.Length == 0 ? 0f : (float)(sum * 100.0 / data.Length);
                    WearWorn = data.Length == 0 ? 0f : worn * 100f / data.Length;
                }
                if (Mod.DebugBackendEnabled)
                    Mod.LogLater("Road wear data: " + WearLanes + " lanes, average " + WearAverage.ToString("0.0") +
                        " %, " + WearWorn.ToString("0.0") + " % at 50 % or more, lanes per 10 % step: " + wearHistogram);
            }
            catch (Exception ex)
            {
                WearLanes = -1;
                Mod.ErrorLater(ex, "Road wear data could not be read.");
            }
        }
    }
}
