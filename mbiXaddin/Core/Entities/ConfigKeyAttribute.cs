/* ========================================================================================================
 * FILE: ConfigKeyAttribute.cs
 * NAMESPACE: mbiXaddin.Core.Entities
 * --------------------------------------------------------------------------------------------------------
 * Marks a config entity's column that names its row or links it to its table: the entity's Validate() raises
 * Critical when the cell is empty. TsvParser reads the mark, and a tab whose header lacks a marked column
 * fails its fetch, so the cache stays last-known-good (part C1 of #706, #701). The entity is the one source of
 * which columns these are; ConfigKeyAttributeTests pins each mark to a Critical in Validate().
 * ======================================================================================================== */

using System;

namespace mbiXaddin.Core.Entities
{
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
    public sealed class ConfigKeyAttribute : Attribute
    {
    }
}
