using System;
using System.Collections.Generic;

namespace mbi.window.pages
{
    /// <summary>A transient form on the starting page. Only an accepted form may create a project.</summary>
    public abstract class ProjectSetup
    {
        /// <summary>Token used to reject delayed input from a closed dialog.</summary>
        public string Session { get; } = Guid.NewGuid().ToString("N");
        /// <summary>Identifies the form layout.</summary>
        public abstract string Layout { get; }
        /// <summary>Current values and feedback supplied by the product.</summary>
        public abstract IReadOnlyDictionary<string, string> Values { get; }
        /// <summary>Allowed choices for each selector.</summary>
        public abstract IReadOnlyDictionary<string, IReadOnlyList<string>> Choices { get; }
        /// <summary>Updates the proposal only.</summary>
        public abstract void Change(string field, string value);
        /// <summary>Accepts valid inputs, returning false if more input is required.</summary>
        public abstract bool Accept();
    }
}
