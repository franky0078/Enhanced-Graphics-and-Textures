using System;
using System.IO;
using System.Text;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;

namespace Advanced_Graphics
{
    // Harbor junction survey: node states and compositions of prefabs and real junctions.
    public partial class RoadMaterialInspector
    {
        private const int MaxHarborNodes = 40;

        private void ExportHarborNodes()
        {
            string folder = Path.Combine(TextureStorage.DataRoot, "Diagnostics", "NetSurfaces", "Harbor");
            Directory.CreateDirectory(folder);
            var prefabSystem = World.GetExistingSystemManaged<PrefabSystem>();
            var report = new StringBuilder("Enhanced Graphics and Textures – harbor junctions\n\n== Prefabs\n");

            using (var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<NetGeometryData>(), ComponentType.ReadOnly<PrefabData>()))
            using (var prefabs = query.ToEntityArray(Allocator.Temp))
            {
                foreach (var prefab in prefabs)
                {
                    string name = MeshPrefabName(prefabSystem, prefab);
                    if (!IsHarborName(name)) continue;
                    var geometry = EntityManager.GetComponentData<NetGeometryData>(prefab);
                    report.AppendLine("# " + name + " | flags " + geometry.m_Flags + " | merge " + geometry.m_MergeLayers +
                        " | surface " + MeshPrefabName(prefabSystem, geometry.m_SurfaceType) + " | style " + geometry.m_StyleType);
                    AppendSurface(report, prefabSystem, geometry.m_SurfaceType);
                    if (EntityManager.HasBuffer<NetGeometryNodeState>(prefab))
                        foreach (var state in EntityManager.GetBuffer<NetGeometryNodeState>(prefab, true))
                            report.AppendLine("  node state: all " + Flags(state.m_CompositionAll) + " any " + Flags(state.m_CompositionAny) +
                                " none " + Flags(state.m_CompositionNone) + " -> " + Flags(state.m_State) + " (" + state.m_MatchType + ")");
                    if (EntityManager.HasBuffer<NetGeometryEdgeState>(prefab))
                        foreach (var state in EntityManager.GetBuffer<NetGeometryEdgeState>(prefab, true))
                            report.AppendLine("  edge state: all " + Flags(state.m_CompositionAll) + " any " + Flags(state.m_CompositionAny) +
                                " none " + Flags(state.m_CompositionNone) + " -> " + Flags(state.m_State));
                    if (EntityManager.HasBuffer<NetGeometryComposition>(prefab))
                        foreach (var composition in EntityManager.GetBuffer<NetGeometryComposition>(prefab, true))
                            AppendComposition(report, prefabSystem, composition.m_Composition, "  composition");
                    report.AppendLine();
                }
            }

            report.AppendLine("== Junctions with a harbor gate road");
            int count = 0;
            using (var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Node>(), ComponentType.ReadOnly<ConnectedEdge>(),
                ComponentType.Exclude<Deleted>(), ComponentType.Exclude<Temp>()))
            using (var nodes = query.ToEntityArray(Allocator.Temp))
            {
                foreach (var node in nodes)
                {
                    if (count >= MaxHarborNodes) break;
                    var edges = EntityManager.GetBuffer<ConnectedEdge>(node, true);
                    bool gate = false, harbor = false;
                    foreach (var connected in edges)
                    {
                        string name = EdgePrefabName(prefabSystem, connected.m_Edge);
                        gate |= name.IndexOf("HarborGate", StringComparison.Ordinal) >= 0;
                        harbor |= IsHarborName(name) && name.IndexOf("HarborGate", StringComparison.Ordinal) < 0;
                    }
                    if (!gate || !harbor || edges.Length < 2) continue;
                    count++;
                    var position = EntityManager.GetComponentData<Node>(node).m_Position;
                    report.AppendLine("# Node " + node.Index + " at (" + position.x.ToString("0") + ", " + position.z.ToString("0") + "), " + edges.Length + " edges");
                    AppendLanes(report, prefabSystem, node, "  node lanes");
                    foreach (var connected in edges)
                    {
                        var edge = connected.m_Edge;
                        if (!EntityManager.HasComponent<Edge>(edge) || !EntityManager.HasComponent<Composition>(edge)) continue;
                        bool start = EntityManager.GetComponentData<Edge>(edge).m_Start == node;
                        var composition = EntityManager.GetComponentData<Composition>(edge);
                        string role = "";
                        if (EntityManager.HasComponent<SurfaceConnection>(edge))
                        {
                            var end = start ? EntityManager.GetComponentData<SurfaceConnection>(edge).m_Start : EntityManager.GetComponentData<SurfaceConnection>(edge).m_End;
                            role = " | cross " + end.m_CrossRole + " flags " + end.m_Flags + " winner " + MeshPrefabName(prefabSystem, end.m_Winner);
                        }
                        report.AppendLine("  edge " + edge.Index + " " + EdgePrefabName(prefabSystem, edge) + " (" + (start ? "start" : "end") + ")" + role);
                        AppendComposition(report, prefabSystem, composition.m_Edge, "    edge");
                        AppendComposition(report, prefabSystem, start ? composition.m_StartNode : composition.m_EndNode, "    node");
                        AppendLanes(report, prefabSystem, edge, "    lanes");
                    }
                    report.AppendLine();
                }
            }
            File.WriteAllText(Path.Combine(folder, "HarborNodes.txt"), report.ToString(), Encoding.UTF8);
            Mod.log.Info("Harbor junction survey: " + count + " junctions in " + folder);
        }

        private void AppendSurface(StringBuilder report, PrefabSystem prefabSystem, Entity surface)
        {
            if (surface == Entity.Null || !EntityManager.HasComponent<NetSurfaceData>(surface)) return;
            var data = EntityManager.GetComponentData<NetSurfaceData>(surface);
            report.AppendLine("  surface priority " + data.m_Priority + " | skip arm count " + data.m_SkipArmCount + " | connection " + Connection(prefabSystem, data.m_Connection));
            if (EntityManager.HasBuffer<NetSurfaceOverride>(surface))
                foreach (var entry in EntityManager.GetBuffer<NetSurfaceOverride>(surface, true))
                    report.AppendLine("  surface override vs " + MeshPrefabName(prefabSystem, entry.m_Surface) + ": priority " + entry.m_Priority +
                        " | connection " + (entry.m_OverrideConnection ? Connection(prefabSystem, entry.m_Connection) : "(default)"));
        }

        private string Connection(PrefabSystem prefabSystem, Entity connection)
        {
            if (connection == Entity.Null) return "none";
            string type = EntityManager.HasComponent<NetSurfaceConnectionData>(connection) ? EntityManager.GetComponentData<NetSurfaceConnectionData>(connection).m_Type.ToString() : "?";
            return MeshPrefabName(prefabSystem, connection) + " (" + type + ")";
        }

        private void AppendComposition(StringBuilder report, PrefabSystem prefabSystem, Entity composition, string label)
        {
            if (composition == Entity.Null || !EntityManager.HasComponent<NetCompositionData>(composition))
            {
                report.AppendLine(label + ": none");
                return;
            }
            var data = EntityManager.GetComponentData<NetCompositionData>(composition);
            report.AppendLine(label + " " + composition.Index + ": " + Flags(data.m_Flags) + " | width " + data.m_Width.ToString("0.##") + " | node offset " + data.m_NodeOffset.ToString("0.##"));
            if (!EntityManager.HasBuffer<NetCompositionPiece>(composition)) return;
            foreach (var piece in EntityManager.GetBuffer<NetCompositionPiece>(composition, true))
                report.AppendLine(new string(' ', label.Length - label.TrimStart().Length + 2) + MeshPrefabName(prefabSystem, piece.m_Piece) +
                    " @" + piece.m_Offset.x.ToString("0.##") + " w " + piece.m_Size.x.ToString("0.##") + " | " + piece.m_SectionFlags + " | " + piece.m_PieceFlags);
        }

        // Lane prefabs of an edge or node with their lane meshes.
        private void AppendLanes(StringBuilder report, PrefabSystem prefabSystem, Entity owner, string label)
        {
            if (!EntityManager.HasBuffer<Game.Net.SubLane>(owner)) return;
            var names = new System.Collections.Generic.SortedSet<string>(StringComparer.Ordinal);
            foreach (var subLane in EntityManager.GetBuffer<Game.Net.SubLane>(owner, true))
            {
                if (!EntityManager.HasComponent<PrefabRef>(subLane.m_SubLane)) continue;
                var lanePrefab = EntityManager.GetComponentData<PrefabRef>(subLane.m_SubLane).m_Prefab;
                if (!EntityManager.HasBuffer<SubMesh>(lanePrefab)) continue;
                var meshes = new System.Collections.Generic.List<string>();
                foreach (var mesh in EntityManager.GetBuffer<SubMesh>(lanePrefab, true)) meshes.Add(MeshPrefabName(prefabSystem, mesh.m_SubMesh));
                if (meshes.Count > 0) names.Add(MeshPrefabName(prefabSystem, lanePrefab) + " -> " + string.Join(", ", meshes));
            }
            report.AppendLine(label + ": " + (names.Count == 0 ? "none with meshes" : string.Join(" | ", names)));
        }

        private string EdgePrefabName(PrefabSystem prefabSystem, Entity edge) =>
            EntityManager.HasComponent<PrefabRef>(edge) ? MeshPrefabName(prefabSystem, EntityManager.GetComponentData<PrefabRef>(edge).m_Prefab) : "";

        private static string Flags(CompositionFlags flags) => "[" + flags.m_General + " | L " + flags.m_Left + " | R " + flags.m_Right + "]";
    }
}
