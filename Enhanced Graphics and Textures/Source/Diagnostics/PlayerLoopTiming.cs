using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.Rendering;

namespace Advanced_Graphics
{
    // Timing log only: main-thread time of every Unity player-loop step, to find slow work outside the mod's systems.
    internal static class PlayerLoopTiming
    {
        private sealed class Marker { }

        private const int HistoryFrames = 4;
        private static bool s_Installed, s_Failed;
        private static long s_Last;
        private static string s_Segment;
        private static readonly Dictionary<string, double>[] s_Frames = new Dictionary<string, double>[HistoryFrames];
        // Render pipeline callbacks: a part of PostLateUpdate.FinishFrameRendering, kept apart so totals stay right.
        private static readonly Dictionary<string, double>[] s_Render = new Dictionary<string, double>[HistoryFrames];
        private static long s_ContextStart, s_CameraStart;
        private static string s_CameraName;
        private static int s_Current;
        private static int s_Completed;

        internal static void Install()
        {
            if (s_Installed || s_Failed) return;
            try
            {
                for (int i = 0; i < HistoryFrames; i++)
                {
                    s_Frames[i] = new Dictionary<string, double>();
                    s_Render[i] = new Dictionary<string, double>();
                }
                var loop = PlayerLoop.GetCurrentPlayerLoop();
                var top = loop.subSystemList;
                if (top == null || top.Length == 0) return;
                var wrapped = new PlayerLoopSystem[top.Length];
                for (int i = 0; i < top.Length; i++)
                {
                    var system = top[i];
                    string prefix = system.type != null ? system.type.Name + "." : "";
                    var steps = new List<PlayerLoopSystem>();
                    if (i == 0) steps.Add(NewMarker(null));
                    if (system.subSystemList != null)
                        foreach (var step in system.subSystemList)
                        {
                            steps.Add(NewMarker(prefix + (step.type != null ? step.type.Name : "?")));
                            steps.Add(step);
                        }
                    system.subSystemList = steps.ToArray();
                    wrapped[i] = system;
                }
                loop.subSystemList = wrapped;
                PlayerLoop.SetPlayerLoop(loop);
                s_Installed = true;
                RenderPipelineManager.beginContextRendering += OnBeginContext;
                RenderPipelineManager.endContextRendering += OnEndContext;
                RenderPipelineManager.beginCameraRendering += OnBeginCamera;
                RenderPipelineManager.endCameraRendering += OnEndCamera;
                Mod.LogLater("[Timing] Player loop timing installed (" + top.Length + " phases).");
            }
            catch (Exception ex)
            {
                s_Failed = true;
                Mod.LogLater("[Timing] Player loop timing is not available: " + ex.Message);
            }
        }

        internal static void Uninstall()
        {
            if (!s_Installed) return;
            s_Installed = false;
            try
            {
                RenderPipelineManager.beginContextRendering -= OnBeginContext;
                RenderPipelineManager.endContextRendering -= OnEndContext;
                RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
                RenderPipelineManager.endCameraRendering -= OnEndCamera;
                var loop = PlayerLoop.GetCurrentPlayerLoop();
                loop.subSystemList = WithoutMarkers(loop.subSystemList);
                PlayerLoop.SetPlayerLoop(loop);
            }
            catch (Exception) { }
        }

        private static PlayerLoopSystem[] WithoutMarkers(PlayerLoopSystem[] systems)
        {
            if (systems == null) return null;
            var kept = new List<PlayerLoopSystem>();
            foreach (var system in systems)
            {
                if (system.type == typeof(Marker)) continue;
                var copy = system;
                copy.subSystemList = WithoutMarkers(system.subSystemList);
                kept.Add(copy);
            }
            return kept.ToArray();
        }

        private static void OnBeginContext(ScriptableRenderContext context, List<Camera> cameras) => s_ContextStart = Stopwatch.GetTimestamp();

        private static void OnEndContext(ScriptableRenderContext context, List<Camera> cameras) => AddRender("render pipeline", s_ContextStart);

        private static void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            s_CameraStart = Stopwatch.GetTimestamp();
            s_CameraName = camera != null ? "camera " + camera.name : "camera";
        }

        private static void OnEndCamera(ScriptableRenderContext context, Camera camera) => AddRender(s_CameraName ?? "camera", s_CameraStart);

        private static void AddRender(string name, long start)
        {
            if (start == 0) return;
            var frame = s_Render[s_Current];
            double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
            frame.TryGetValue(name, out double sum);
            frame[name] = sum + ms;
        }

        private static PlayerLoopSystem NewMarker(string segment) => new PlayerLoopSystem
        {
            type = typeof(Marker),
            updateDelegate = () => Begin(segment)
        };

        // A null segment marks the start of a new frame.
        private static void Begin(string segment)
        {
            long now = Stopwatch.GetTimestamp();
            if (s_Segment != null)
            {
                var frame = s_Frames[s_Current];
                double ms = (now - s_Last) * 1000.0 / Stopwatch.Frequency;
                frame.TryGetValue(s_Segment, out double sum);
                frame[s_Segment] = sum + ms;
            }
            if (segment == null)
            {
                s_Current = (s_Current + 1) % HistoryFrames;
                s_Frames[s_Current].Clear();
                s_Render[s_Current].Clear();
                s_Completed++;
                segment = "Frame start";
            }
            s_Segment = segment;
            s_Last = now;
        }

        // Steps from 10 ms on of the previous frames, newest last.
        internal static string RecentText(int frames)
        {
            if (!s_Installed) return "";
            var text = new StringBuilder();
            for (int back = Math.Min(frames, Math.Min(HistoryFrames - 1, s_Completed - 1)); back >= 1; back--)
            {
                var frame = s_Frames[(s_Current - back + HistoryFrames) % HistoryFrames];
                var steps = new List<KeyValuePair<string, double>>();
                double total = 0;
                foreach (var pair in frame)
                {
                    total += pair.Value;
                    if (pair.Value >= 10.0) steps.Add(pair);
                }
                if (steps.Count == 0) continue;
                steps.Sort((a, b) => b.Value.CompareTo(a.Value));
                text.Append(text.Length == 0 ? "" : "; ").Append('[').Append(-back).Append("] ").Append(total.ToString("0")).Append(" ms: ");
                for (int i = 0; i < steps.Count && i < 4; i++)
                    text.Append(i == 0 ? "" : ", ").Append(steps[i].Key).Append(' ').Append(steps[i].Value.ToString("0")).Append(" ms");
                var render = s_Render[(s_Current - back + HistoryFrames) % HistoryFrames];
                if (render.Count > 0)
                {
                    text.Append(" (inside:");
                    foreach (var pair in render) text.Append(' ').Append(pair.Key).Append(' ').Append(pair.Value.ToString("0")).Append(" ms,");
                    text.Length--;
                    text.Append(')');
                }
            }
            return text.ToString();
        }
    }
}
