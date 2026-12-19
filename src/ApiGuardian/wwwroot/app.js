async function loadDashboard() {
  const response = await fetch('/api/dashboard');
  if (!response.ok) throw new Error('Unable to load dashboard');
  const data = await response.json();
  document.querySelector('#target-count').textContent = data.targetCount;
  document.querySelector('#healthy-count').textContent = data.healthyCount;
  document.querySelector('#unhealthy-count').textContent = data.unhealthyCount;
  document.querySelector('#availability').textContent = `${data.availabilityPercent.toFixed(1)}%`;

  document.querySelector('#targets').innerHTML = data.targets.map(item => {
    const healthy = item.latest?.healthy;
    const status = item.latest ? (healthy ? 'Healthy' : 'Unhealthy') : 'Pending';
    const latency = item.latest?.latencyMilliseconds ?? item.averageLatencyMilliseconds;
    return `<article class="target">
      <div><strong>${escapeHtml(item.target.name)}</strong><div class="target-url">${escapeHtml(item.target.url)}</div></div>
      <div>${item.availabilityPercent.toFixed(1)}% availability</div>
      <div class="status ${healthy ? 'healthy' : 'unhealthy'}">${status}<br>${latency} ms</div>
    </article>`;
  }).join('') || '<p>No targets configured.</p>';

  document.querySelector('#alerts').innerHTML = data.alerts.length
    ? data.alerts.slice(0, 10).map(alert =>
      `<div class="alert">${escapeHtml(alert.message)} · ${new Date(alert.createdAt).toLocaleString()}</div>`).join('')
    : '<p>No alerts.</p>';
}

function escapeHtml(value) {
  const element = document.createElement('div');
  element.textContent = value ?? '';
  return element.innerHTML;
}

document.querySelector('#refresh').addEventListener('click', loadDashboard);
loadDashboard().catch(error => document.querySelector('#targets').textContent = error.message);
setInterval(loadDashboard, 30000);
