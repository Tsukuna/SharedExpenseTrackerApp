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
    const isDark = document.documentElement.classList.contains('dark');
    const labelColor = isDark ? '#94A3B8' : '#64748B';
    const valueColor = isDark ? '#F8FAFC' : '#0F172A';

    const options = {
        chart: {
            type: 'donut',
            height: 300,
            fontFamily: 'Inter, sans-serif',
            background: 'transparent',
            animations: { enabled: true, speed: 600 }
        },
        theme: {
            mode: isDark ? 'dark' : 'light'
        },
        series: [paidAmount, unpaidAmount],
        labels: ['Paid', 'Unpaid'],
        colors: ['#10b981', '#ef4444'],
        legend: {
            position: 'bottom',
            fontFamily: 'Inter, sans-serif',
            fontSize: '13px',
            labels: { colors: labelColor }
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
                            color: labelColor
                        },
                        value: {
                            show: true,
                            fontSize: '24px',
                            fontFamily: 'Inter, sans-serif',
                            fontWeight: '700',
                            color: valueColor,
                            formatter: (val) => {
                                const num = parseFloat(val);
                                if (isNaN(num) || total === 0) return '0%';
                                return Math.round((num / total) * 100) + '%';
                            }
                        },
                        total: {
                            show: true,
                            label: 'Settled',
                            color: labelColor,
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
            theme: isDark ? 'dark' : 'light',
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

    $(document).off('themeChanged.expenseChart').on('themeChanged.expenseChart', function (_e, darkNow) {
        const nextLabel = darkNow ? '#94A3B8' : '#64748B';
        const nextValue = darkNow ? '#F8FAFC' : '#0F172A';
        chart.updateOptions({
            theme: { mode: darkNow ? 'dark' : 'light' },
            legend: { labels: { colors: nextLabel } },
            tooltip: { theme: darkNow ? 'dark' : 'light' },
            plotOptions: {
                pie: {
                    donut: {
                        labels: {
                            name: { color: nextLabel },
                            value: { color: nextValue },
                            total: { color: nextLabel }
                        }
                    }
                }
            }
        });
    });

    return chart;
}
