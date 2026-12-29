// Admin dashboard: money and orders charts with one shared period switch.
(function () {
    'use strict';
    var data = JSON.parse(document.getElementById('dashData').textContent);
    var BLUE = '#2563eb', INK = '#0f172a', MUTED = '#64748b', GRID = '#e8ecf2';
    var byId = function (id) { return document.getElementById(id); };
    var money = function (v) { return '$' + Number(v).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 }); };
    var count = function (v) { return Number(v).toLocaleString('en-US'); };

    var clock = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });
    document.querySelectorAll('.dash time[data-utc]').forEach(function (el) { el.textContent = clock.format(Number(el.dataset.utc)); });

    function rows(range) {
        return range === 'm6' ? data.m6 : data.d30.slice(-Number(range));
    }

    // Vertical guide line under the pointer.
    var crosshair = {
        id: 'crosshair',
        afterDatasetsDraw: function (chart) {
            var active = chart.tooltip && chart.tooltip.getActiveElements();
            if (chart.config.type !== 'line' || !active || !active.length) return;
            var ctx = chart.ctx, x = active[0].element.x, area = chart.chartArea;
            ctx.save(); ctx.strokeStyle = '#94a3b8'; ctx.lineWidth = 1;
            ctx.beginPath(); ctx.moveTo(x, area.top); ctx.lineTo(x, area.bottom); ctx.stroke(); ctx.restore();
        }
    };

    function options(format, whole, emptyMax) {
        return {
            responsive: true, maintainAspectRatio: false, animation: { duration: 250 },
            interaction: { mode: 'index', intersect: false },
            plugins: {
                legend: { display: false },
                tooltip: {
                    backgroundColor: INK, padding: 10, cornerRadius: 8, displayColors: false,
                    titleFont: { family: 'inherit', weight: '500' }, bodyFont: { family: 'inherit', weight: '700', size: 14 },
                    callbacks: { label: function (c) { return format(c.parsed.y); } }
                }
            },
            scales: {
                x: { grid: { display: false }, border: { color: '#cbd5e1' }, ticks: { color: MUTED, maxRotation: 0, autoSkip: true, autoSkipPadding: 18 } },
                y: {
                    beginAtZero: true, suggestedMax: emptyMax, border: { display: false }, grid: { color: GRID },
                    ticks: { color: MUTED, maxTicksLimit: 5, precision: whole ? 0 : undefined, callback: function (v) { return whole ? count(v) : '$' + Number(v).toLocaleString('en-US'); } }
                }
            }
        };
    }

    Chart.defaults.font.family = getComputedStyle(document.body).fontFamily;
    var revenue = new Chart(byId('revenueChart'), {
        type: 'line', plugins: [crosshair],
        data: { labels: [], datasets: [{ data: [], borderColor: BLUE, borderWidth: 2, backgroundColor: 'rgba(37, 99, 235, .1)', fill: true, tension: 0, borderJoinStyle: 'round', pointRadius: 0, pointHoverRadius: 5, pointHoverBackgroundColor: BLUE, pointHoverBorderColor: '#fff', pointHoverBorderWidth: 2 }] },
        options: options(money, false, 10)
    });
    var orders = new Chart(byId('ordersChart'), {
        type: 'bar',
        data: { labels: [], datasets: [{ data: [], backgroundColor: BLUE, hoverBackgroundColor: '#1d4ed8', maxBarThickness: 24, borderRadius: { topLeft: 4, topRight: 4 }, borderSkipped: 'bottom' }] },
        options: options(function (v) { return count(v) + (v === 1 ? ' order' : ' orders'); }, true, 4)
    });

    function show(range) {
        var list = rows(range);
        [[revenue, 'Revenue'], [orders, 'Orders']].forEach(function (pair) {
            pair[0].data.labels = list.map(function (x) { return x.Label; });
            pair[0].data.datasets[0].data = list.map(function (x) { return x[pair[1]]; });
            pair[0].update();
        });
        var sum = function (key) { return list.reduce(function (t, x) { return t + x[key]; }, 0); };
        byId('revenueTotal').textContent = money(sum('Revenue'));
        byId('ordersTotal').textContent = count(sum('Orders'));
        byId('revenueNote').hidden = sum('Revenue') > 0;
        byId('ordersNote').hidden = sum('Orders') > 0;
        byId('chartTable').replaceChildren.apply(byId('chartTable'), list.map(function (x) {
            var tr = document.createElement('tr');
            [x.Label, money(x.Revenue), count(x.Orders)].forEach(function (text, i) {
                var td = document.createElement('td');
                td.textContent = text;
                if (i) td.className = 'text-end';
                tr.append(td);
            });
            return tr;
        }));
        document.querySelectorAll('[data-range]').forEach(function (b) { b.setAttribute('aria-pressed', String(b.dataset.range === range)); });
    }
    document.querySelectorAll('[data-range]').forEach(function (b) {
        b.addEventListener('click', function () { show(b.dataset.range); });
    });
    show('30');
})();
