namespace TaskFlow.ViewModels
{
    // Describes the delete-confirmation modal rendered by Views/Shared/_DeleteModal.cshtml
    public class DeleteModalViewModel
    {
        public string ModalId { get; set; } = "deleteModal";
        public string Controller { get; set; } = string.Empty;
        public string Action { get; set; } = "Delete";
        public string Question { get; set; } = "Are you sure you want to delete this item?";
        public string Warning { get; set; } = "This action cannot be undone.";
        public string ButtonText { get; set; } = "Delete";
    }
}
