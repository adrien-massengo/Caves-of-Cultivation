using System;

namespace XRL.World.Parts
{
    // Base for NEW parts with saved state. The game saves the fields of an ordinary part by position, so such a part can never gain a field once it has
    // been released. A part derived from this class saves its public fields by name (SerializationWriter.WriteNamedFields) with a version number: a
    // later release may add a field: an old save leaves it at its initial value, then Upgrade runs.
    // Rules, checked by tools/qeb/layout_guard: public fields that can be written, without a save attribute or a name used in a base class; bool, byte,
    // char, int, long, float, double, string, enums, IComposite classes, and arrays, List and Dictionary of these. Any other type (short, HashSet, Cell,
    // GameObject, DateTime ..) stops the reading of this part or comes back changed; keep creatures by ID. Never remove, rename or retype a released
    // field. Upgrade runs while the object is still loading: it must not use other parts or objects. Released parts are never moved to this base.
    [Serializable]
    public abstract class QebVersionedPart : IPart
    {
        public int Version;
        protected abstract int CurrentVersion { get; }
        // From an older saved version to CurrentVersion. Called after all saved fields were read.
        protected virtual void Upgrade(int from) { }
        public override void Write(GameObject Basis, SerializationWriter Writer) { Version = CurrentVersion; Writer.WriteNamedFields(this, GetType()); }
        public override void Read(GameObject Basis, SerializationReader Reader)
        {
            Version = 0; Reader.ReadNamedFields(this, GetType());
            if (Version < CurrentVersion) { Upgrade(Version); Version = CurrentVersion; }
        }
    }
}
