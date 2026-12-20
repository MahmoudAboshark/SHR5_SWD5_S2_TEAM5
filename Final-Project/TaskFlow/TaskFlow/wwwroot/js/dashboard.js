// Dashboard charts. Data comes from data-values attributes written by the server (comma separated).
(function () {
    if (typeof Chart === "undefined") return;

    let charts = [];

    function readValues(id) {
        const canvas = document.getElementById(id);
        if (!canvas) return null;
        return (canvas.dataset.values || "").split(",").map(function (v) { return Number(v) || 0; });
    }

    function renderCharts() {
        const light = document.body.classList.contains("light-mode");
        const textColor = light ? "#64748b" : "#aab6c9";
        const gridColor = light ? "rgba(15,23,42,.08)" : "rgba(148,163,184,.15)";
        const borderColor = light ? "#ffffff" : "#151d2e";

        Chart.defaults.color = textColor;
        Chart.defaults.font.family = "Inter, Segoe UI, sans-serif";

        charts.forEach(function (chart) { chart.destroy(); });
        charts = [];

        const statusValues = readValues("taskStatusChart");
        if (statusValues) {
            charts.push(new Chart(document.getElementById("taskStatusChart"), {
                type: "doughnut",
                data: {
                    labels: ["To Do", "In Progress", "Completed"],
                    datasets: [{
                        data: statusValues,
                        backgroundColor: ["#fbbf24", "#6d8cff", "#34d399"],
                        borderColor: borderColor,
                        borderWidth: 3
                    }]
                },
                options: {
                    responsive: true,
                    plugins: { legend: { position: "bottom" } }
                }
            }));
        }

        const priorityValues = readValues("taskPriorityChart");
        if (priorityValues) {
            charts.push(new Chart(document.getElementById("taskPriorityChart"), {
                type: "bar",
                data: {
                    labels: ["Low", "Medium", "High"],
                    datasets: [{
                        label: "Tasks",
                        data: priorityValues,
                        backgroundColor: ["#34d399", "#fbbf24", "#fb7185"],
                        borderRadius: 8
                    }]
                },
                options: {
                    responsive: true,
                    plugins: { legend: { display: false } },
                    scales: {
                        x: { grid: { display: false }, ticks: { color: textColor } },
                        y: { beginAtZero: true, ticks: { precision: 0, color: textColor }, grid: { color: gridColor } }
                    }
                }
            }));
        }
    }

    renderCharts();
    document.addEventListener("themechange", renderCharts);
})();
