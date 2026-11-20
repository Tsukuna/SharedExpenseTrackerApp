/**
 * Initialise the paid/unpaid donut chart.
 * @param {string} elementId  - The container div ID
 * @param {number} paidAmount
 * @param {number} unpaidAmount
 */
function initExpenseChart(elementId, paidAmount, unpaidAmount) {
    const el = document.getElementById(elementId);
    if (!el || typeof ApexCharts === 'undefined') return;

    const total = paidAmount + unpaidAmount;

    const options = {
        chart: {
            type: 'donut',
            height: 300,
            fontFamily: 'Inter, sans-serif',
            animations: { enabled: true, speed: 600 }
        },
        series: [paidAmount, unpaidAmount],
        labels: ['Paid', 'Unpaid'],
        colors: ['#10b981', '#ef4444'],
        legend: {
            position: 'bottom',
            fontFamily: 'Inter, sans-serif',
            fontSize: '13px',
            labels: { colors: '#64748b' }
        },
        dataLabels: {
            enabled: false
        },
        plotOptions: {
            pie: {
                donut: {
                    size: '68%',
                    labels: {
                        show: true,
                        name: {
                            show: true,
                            fontSize: '13px',
                            fontFamily: 'Inter, sans-serif',
                            color: '#64748b'
                        },
                        value: {
                            show: true,
                            fontSize: '24px',
                            fontFamily: 'Inter, sans-serif',
                            fontWeight: '700',
                            color: '#0f172a',
                            formatter: (val) => {
                                const num = parseFloat(val);
                                if (isNaN(num) || total === 0) return '0%';
                                return Math.round((num / total) * 100) + '%';
                            }
                        },
                        total: {
                            show: true,
                            label: 'Settled',
                            color: '#64748b',
                            fontSize: '13px',
                            fontFamily: 'Inter, sans-serif',
                            formatter: () => {
                                if (total === 0) return '0%';
                                return Math.round((paidAmount / total) * 100) + '%';
                            }
                        }
                    }
                }
            }
        },
        tooltip: {
            y: {
                formatter: (val) => {
                    const pct = total > 0 ? ((val / total) * 100).toFixed(1) : 0;
                    return val.toLocaleString() + ' MMK (' + pct + '%)';
                }
            }
        },
        stroke: { show: false }
    };

    const chart = new ApexCharts(el, options);
    chart.render();

    return chart;
}
