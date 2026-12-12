// v0.6.1.5 compatibility shims for game API members that 2.0.213 (Diaspora branch) removed or turned into stubs.
// The 2.0.211 build (VERSION_1_0, defined by the game's mod compiler) keeps calling the original game members.
//
// VERIFIED_LOCAL, 2.0.213.22 (XRL.World.Parts.Mutations, XRL.World.Parts.Mutation.BaseMutation, XRL.MutationFactory):
//  * Mutations.GetMutationByName(string) was removed. 2.0.211 matched the instance's IPart.Name, which is the type
//    name (ModManager.ResolveTypeName); the extension below keeps that exact rule. On 2.0.211 the instance method
//    still exists and always takes precedence over an extension method.
//  * Mutations.AddMutation(string Class, int Level) still compiles but calls BaseMutation.Create(string), which now
//    throws NotImplementedException; mutations are created from their MutationEntry
//    (MutationFactory.TryGetFirstMutationEntryByClass, then Mutations.AddMutation(MutationEntry, int)).
using XRL.World.Parts;
using XRL.World.Parts.Mutation;

// Namespace XRL.World: enclosing for the mod's XRL.World.Parts / XRL.World.Effects code and imported by its other files.
namespace XRL.World
{
    public static class QebMutationsCompat
    {
#if !VERSION_1_0
        public static BaseMutation GetMutationByName(this Mutations Mutations, string Name)
        {
            var list = Mutations?.MutationList;
            if (list == null || string.IsNullOrEmpty(Name)) return null;
            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                if (m != null && m.Name == Name) return m;
            }
            return null;
        }
#endif

        /// <summary>Adds the mutation whose implementation class is <paramref name="Class"/> (2.0.211: the original
        /// AddMutation(string, int) call). Returns nothing: the callers look the mutation up afterwards, and the
        /// game's AddMutation overloads return int on 2.0.211.58 (VERIFIED_LOCAL decompile, Mutations.cs:444).</summary>
        public static void QebAddMutationByClass(this Mutations Mutations, string Class, int Level)
        {
#if VERSION_1_0
            Mutations.AddMutation(Class, Level);
#else
            if (XRL.MutationFactory.TryGetFirstMutationEntryByClass(Class, out var entry))
                Mutations.AddMutation(entry, Level);
            else
                MetricsManager.LogWarning("Caves of Cultivation: no mutation entry for class " + Class);
#endif
        }
    }
}
