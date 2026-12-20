// Kanban board: drag and drop with a small AJAX POST to TasksController.UpdateStatus.
// This is the only AJAX call in the app; everything else is plain MVC (form POST + redirect).
(function () {
    const board = document.getElementById("kanbanBoard");
    if (!board) return;

    const updateUrl = board.dataset.updateUrl;
    const currentUserId = board.dataset.currentUser || "";
    const tokenInput = document.querySelector('input[name="__RequestVerificationToken"]');
    const token = tokenInput ? tokenInput.value : "";
    let draggedId = null;

    function updateCounts() {
        board.querySelectorAll(".kanban-column").forEach(function (column) {
            const count = column.querySelectorAll(".kanban-task").length;
            column.querySelector(".task-count").textContent = count;
        });
    }

    function clearDragOver() {
        board.querySelectorAll(".kanban-column").forEach(function (col) {
            col.classList.remove("drag-over");
        });
    }

    board.querySelectorAll(".kanban-task").forEach(function (card) {
        card.addEventListener("dragstart", function (event) {
            draggedId = card.dataset.taskId;
            event.dataTransfer.effectAllowed = "move";
            event.dataTransfer.setData("text/plain", draggedId);
            card.classList.add("dragging");
        });

        card.addEventListener("dragend", function () {
            card.classList.remove("dragging");
            clearDragOver();
        });
    });

    board.querySelectorAll(".kanban-column").forEach(function (column) {
        column.addEventListener("dragover", function (event) {
            event.preventDefault();
            column.classList.add("drag-over");
        });

        column.addEventListener("dragleave", function (event) {
            if (!column.contains(event.relatedTarget)) column.classList.remove("drag-over");
        });

        column.addEventListener("drop", async function (event) {
            event.preventDefault();
            column.classList.remove("drag-over");

            const id = draggedId || event.dataTransfer.getData("text/plain");
            draggedId = null;
            const card = board.querySelector('.kanban-task[data-task-id="' + id + '"]');
            const status = column.dataset.status;
            const label = column.dataset.label || status;
            if (!card || !status) return;

            const previousColumn = card.closest(".kanban-column");
            if (previousColumn === column) return;

            // Move immediately for a responsive feel; revert if the server rejects the change.
            column.querySelector(".kanban-cards").appendChild(card);
            updateCounts();

            try {
                const response = await fetch(updateUrl, {
                    method: "POST",
                    headers: {
                        "RequestVerificationToken": token,
                        "X-Requested-With": "XMLHttpRequest",
                        "Content-Type": "application/x-www-form-urlencoded; charset=UTF-8"
                    },
                    body: new URLSearchParams({ id: id, status: status }).toString()
                });

                if (response.status === 401) {
                    throw new Error("Your session has expired. Please sign in again.");
                }

                let result = null;
                try { result = await response.json(); } catch (e) { /* not JSON */ }

                if (!response.ok || !result || !result.success) {
                    throw new Error((result && result.message) || "The task could not be moved.");
                }

                card.dataset.status = status;
                window.showToast("success", "Task moved to " + label + ".");
            } catch (error) {
                previousColumn.querySelector(".kanban-cards").appendChild(card);
                updateCounts();
                window.showToast("error", error.message || "Could not move the task.");
            }
        });
    });

    // Quick filters (client-side only; they just hide or show cards).
    board.parentElement.querySelectorAll(".kanban-filter").forEach(function (button) {
        button.addEventListener("click", function () {
            board.parentElement.querySelectorAll(".kanban-filter").forEach(function (btn) {
                btn.classList.remove("btn-primary", "active");
                btn.classList.add("btn-outline-primary");
            });
            button.classList.add("btn-primary", "active");
            button.classList.remove("btn-outline-primary");

            const filter = button.dataset.filter;
            board.querySelectorAll(".kanban-task").forEach(function (card) {
                const show = filter === "all" ||
                    (filter === "high" && card.dataset.priority === "High") ||
                    (filter === "mine" && currentUserId !== "" && card.dataset.assignee === currentUserId);
                card.classList.toggle("d-none", !show);
            });
        });
    });
})();
