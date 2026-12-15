using System;
using mbi.platform.editing;

namespace mbi.platform
{
    /// <summary>
    /// What a finding, a row or a drawn shape is about (design-shell.md 7.6): a kind and a key. The kind compares as exact
    /// text, because a module spells its kinds as constants. The key compares as the workbook's row keys do
    /// (<see cref="TableReading.KeyComparer"/>, ordinally and ignoring case), because it names a row or is built from one,
    /// so a finding and a drawn shape about the same row meet even when their keys were typed in different cases.
    /// <c>default(EntityRef)</c> is empty and stands for nothing: a drawn shape with an empty entity is drawing only, and
    /// is never picked or selected. A module builds a row's key from <see cref="RowSnapshot.Key"/>, never from a cell's
    /// text as typed.
    /// </summary>
    public readonly struct EntityRef : IEquatable<EntityRef>
    {
        /// <summary>Creates a reference.</summary>
        /// <param name="kind">What kind of thing it is, such as "row", "pile" or "bar".</param>
        /// <param name="key">Which one, such as "supports/A1" or "P-01".</param>
        /// <exception cref="ArgumentException">The kind or the key is null, empty or white space.</exception>
        public EntityRef(string kind, string key)
        {
            if (string.IsNullOrWhiteSpace(kind)) throw new ArgumentException("An entity names its kind.", nameof(kind));
            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException("An entity names its key.", nameof(key));
            Kind = kind;
            Key = key;
        }

        /// <summary>What kind of thing it is, or null when the reference is empty.</summary>
        public string Kind { get; }

        /// <summary>Which one, as it was given, or null when the reference is empty.</summary>
        public string Key { get; }

        /// <summary>Whether the reference stands for nothing: <c>default(EntityRef)</c>.</summary>
        public bool IsEmpty => Kind == null;

        /// <summary>
        /// Whether both name the same kind, as exact text, and the same key, as row keys compare; two empty references
        /// are equal.
        /// </summary>
        public bool Equals(EntityRef other)
            => string.Equals(Kind, other.Kind, StringComparison.Ordinal) && TableReading.KeyComparer.Equals(Key, other.Key);

        /// <inheritdoc />
        public override bool Equals(object obj) => obj is EntityRef other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode()
            => IsEmpty ? 0 : unchecked(StringComparer.Ordinal.GetHashCode(Kind) * 397 ^ TableReading.KeyComparer.GetHashCode(Key));

        /// <summary>Whether both name the same kind and key.</summary>
        public static bool operator ==(EntityRef left, EntityRef right) => left.Equals(right);

        /// <summary>Whether they name a different kind or key.</summary>
        public static bool operator !=(EntityRef left, EntityRef right) => !left.Equals(right);

        /// <summary>"kind:key", or "(none)" for an empty reference.</summary>
        public override string ToString() => IsEmpty ? "(none)" : Kind + ":" + Key;
    }
}
