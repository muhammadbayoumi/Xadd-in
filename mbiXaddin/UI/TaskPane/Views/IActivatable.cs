/* ========================================================================================================
 * FILE: IActivatable.cs
 * NAMESPACE: mbiXaddin.UI.TaskPane.Views
 * --------------------------------------------------------------------------------------------------------
 * Implement on any task-pane view/panel that needs to load data when it becomes the active view.
 * The host (HostControl and the tab-shell views) calls OnActivated() right after the view is shown.
 * ======================================================================================================== */

namespace mbiXaddin.UI.TaskPane.Views
{
    /// <summary>
    /// Implement on any tab content panel that needs to load data when activated.
    /// </summary>
    public interface IActivatable
    {
        void OnActivated();
    }
}
