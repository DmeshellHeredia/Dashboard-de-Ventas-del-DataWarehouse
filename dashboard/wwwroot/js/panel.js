/* panel.js — gráficos Chart.js para el dashboard de ventas (tema claro) */
(function () {
    'use strict';

    if (!window.PANEL) return;

    const d = window.PANEL;

    const PALETA = [
        '#3b82f6', '#10b981', '#f59e0b', '#8b5cf6',
        '#f43f5e', '#06b6d4', '#84cc16', '#f97316',
        '#ec4899', '#14b8a6'
    ];

    const ESTADO_COLOR = {
        Shipped:   '#10b981',
        Delivered: '#3b82f6',
        Pending:   '#f59e0b',
        Cancelled: '#f43f5e'
    };

    Chart.defaults.color       = '#64748b';
    Chart.defaults.borderColor = '#e2e8f0';
    Chart.defaults.font.family = "'Segoe UI', system-ui, sans-serif";
    Chart.defaults.font.size   = 12;

    function fmt(v) {
        return '$' + Number(v).toLocaleString('es-419', {
            minimumFractionDigits: 0,
            maximumFractionDigits: 0
        });
    }

    function crear(id, cfg) {
        const el = document.getElementById(id);
        if (!el) return null;
        return new Chart(el, cfg);
    }

    /* Evolución mensual de ingresos — línea */
    crear('grafIngresosMes', {
        type: 'line',
        data: {
            labels: d.meses,
            datasets: [{
                label: 'Ingresos confirmados',
                data: d.ingresosMes,
                borderColor: '#3b82f6',
                backgroundColor: 'rgba(59,130,246,0.07)',
                tension: 0.4,
                fill: true,
                pointRadius: 4,
                pointBackgroundColor: '#3b82f6',
                pointHoverRadius: 6
            }]
        },
        options: {
            responsive: true,
            plugins: {
                legend: { display: false },
                tooltip: { callbacks: { label: ctx => fmt(ctx.parsed.y) } }
            },
            scales: {
                y: {
                    grid: { color: '#f1f5f9' },
                    ticks: { callback: v => fmt(v) }
                },
                x: { grid: { display: false } }
            }
        }
    });

    /* Ingresos por categoría — barras verticales */
    crear('grafCategorias', {
        type: 'bar',
        data: {
            labels: d.categorias,
            datasets: [{
                label: 'Ingresos',
                data: d.ingresosCat,
                backgroundColor: PALETA,
                borderRadius: 6,
                borderSkipped: false
            }]
        },
        options: {
            responsive: true,
            plugins: {
                legend: { display: false },
                tooltip: { callbacks: { label: ctx => fmt(ctx.parsed.y) } }
            },
            scales: {
                y: {
                    grid: { color: '#f1f5f9' },
                    ticks: { callback: v => fmt(v) }
                },
                x: { grid: { display: false } }
            }
        }
    });

    /* Top 10 productos — barras horizontales */
    crear('grafTopProductos', {
        type: 'bar',
        data: {
            labels: d.nombresTop,
            datasets: [{
                label: 'Ingresos',
                data: d.ingresosTop,
                backgroundColor: 'rgba(16,185,129,0.75)',
                borderRadius: 4,
                borderSkipped: false
            }]
        },
        options: {
            indexAxis: 'y',
            responsive: true,
            plugins: {
                legend: { display: false },
                tooltip: { callbacks: { label: ctx => fmt(ctx.parsed.x) } }
            },
            scales: {
                x: {
                    grid: { color: '#f1f5f9' },
                    ticks: { callback: v => fmt(v) }
                },
                y: { grid: { display: false } }
            }
        }
    });

    /* Participación por categoría — dona (%) */
    crear('grafParticipCat', {
        type: 'doughnut',
        data: {
            labels: d.participCatLabels,
            datasets: [{
                data: d.participCatData,
                backgroundColor: PALETA,
                borderWidth: 2,
                borderColor: '#ffffff'
            }]
        },
        options: {
            responsive: true,
            cutout: '60%',
            plugins: {
                legend: { position: 'bottom', labels: { boxWidth: 12, padding: 10 } },
                tooltip: { callbacks: { label: ctx => ctx.label + ': ' + Number(ctx.parsed).toFixed(1) + '%' } }
            }
        }
    });

    /* Crecimiento mensual de ingresos — barras (% con signo) */
    crear('grafCrecimiento', {
        type: 'bar',
        data: {
            labels: d.crecMeses,
            datasets: [{
                label: 'Crecimiento %',
                data: d.crecData,
                backgroundColor: (d.crecData || []).map(v => Number(v) >= 0 ? 'rgba(16,185,129,0.75)' : 'rgba(244,63,94,0.75)'),
                borderRadius: 4,
                borderSkipped: false
            }]
        },
        options: {
            responsive: true,
            plugins: {
                legend: { display: false },
                tooltip: { callbacks: { label: ctx => Number(ctx.parsed.y).toFixed(1) + '%' } }
            },
            scales: {
                y: { grid: { color: '#f1f5f9' }, ticks: { callback: v => v + '%' } },
                x: { grid: { display: false } }
            }
        }
    });

    /* Top 10 ciudades por ingresos — barras horizontales */
    crear('grafCiudades', {
        type: 'bar',
        data: {
            labels: d.ciudades,
            datasets: [{
                label: 'Ingresos',
                data: d.ingCiudad,
                backgroundColor: 'rgba(59,130,246,0.75)',
                borderRadius: 4,
                borderSkipped: false
            }]
        },
        options: {
            indexAxis: 'y',
            responsive: true,
            plugins: {
                legend: { display: false },
                tooltip: { callbacks: { label: ctx => fmt(ctx.parsed.x) } }
            },
            scales: {
                x: { grid: { color: '#f1f5f9' }, ticks: { callback: v => fmt(v) } },
                y: { grid: { display: false } }
            }
        }
    });

    /* Ingresos por trimestre — barras verticales */
    crear('grafTrimestre', {
        type: 'bar',
        data: {
            labels: d.trimestres,
            datasets: [{
                label: 'Ingresos',
                data: d.ingTrim,
                backgroundColor: 'rgba(139,92,246,0.75)',
                borderRadius: 6,
                borderSkipped: false
            }]
        },
        options: {
            responsive: true,
            plugins: {
                legend: { display: false },
                tooltip: { callbacks: { label: ctx => fmt(ctx.parsed.y) } }
            },
            scales: {
                y: { grid: { color: '#f1f5f9' }, ticks: { callback: v => fmt(v) } },
                x: { grid: { display: false } }
            }
        }
    });

    /* Estado de órdenes — dona (panel derecho) */
    crear('grafEstados', {
        type: 'doughnut',
        data: {
            labels: d.estados,
            datasets: [{
                data: d.cantEstados,
                backgroundColor: d.estados.map(e => ESTADO_COLOR[e] ?? '#94a3b8'),
                borderWidth: 2,
                borderColor: '#ffffff'
            }]
        },
        options: {
            responsive: true,
            cutout: '65%',
            plugins: {
                legend: { display: false },
                tooltip: {
                    callbacks: {
                        label: ctx => ctx.label + ': ' + ctx.parsed.toLocaleString('es-419')
                    }
                }
            }
        }
    });

}());
