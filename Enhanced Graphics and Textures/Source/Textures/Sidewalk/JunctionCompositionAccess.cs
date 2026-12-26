using Game;
using Game.Common;
using Game.Net;
using Unity.Entities;

namespace Advanced_Graphics
{
    // Never updated: holds the write access to Composition, so no other system waits for it.
    public partial class JunctionCompositionAccess : GameSystemBase
    {
        internal ComponentLookup<Composition> Compositions;
        internal ComponentLookup<Deleted> Deleted;

        protected override void OnCreate()
        {
            base.OnCreate();
            Compositions = GetComponentLookup<Composition>(false);
            Deleted = GetComponentLookup<Deleted>(true);
        }

        protected override void OnUpdate() { }

        // Waits once for jobs using Composition instead of on every single access.
        internal void Begin()
        {
            EntityManager.CompleteDependencyBeforeRW<Composition>();
            Compositions.Update(this);
            Deleted.Update(this);
        }
    }
}
