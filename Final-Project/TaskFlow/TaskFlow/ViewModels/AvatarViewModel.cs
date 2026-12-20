namespace TaskFlow.ViewModels
{
    // Model for the _Avatar partial: the user's photo when one is uploaded,
    // otherwise the colored-initial avatar.
    public class AvatarViewModel
    {
        public string? AvatarPath { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string CssClass { get; set; } = "task-avatar";
    }
}
