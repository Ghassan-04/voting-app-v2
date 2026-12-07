(function () {
  var optionsEl = document.getElementById('options');
  var totalEl = document.getElementById('total');
  var connEl = document.getElementById('connection');
  var rows = {};

  function ensureRow(opt) {
    if (rows[opt.key]) return rows[opt.key];
    var row = document.createElement('div');
    row.className = 'row';
    var head = document.createElement('div');
    head.className = 'head';
    var name = document.createElement('span');
    var stats = document.createElement('span');
    head.appendChild(name);
    head.appendChild(stats);
    var bar = document.createElement('div');
    bar.className = 'bar';
    var fill = document.createElement('div');
    fill.className = 'fill ' + opt.key;
    bar.appendChild(fill);
    row.appendChild(head);
    row.appendChild(bar);
    optionsEl.appendChild(row);
    rows[opt.key] = { name: name, stats: stats, fill: fill };
    return rows[opt.key];
  }

  function render(results) {
    results.options.forEach(function (opt) {
      var row = ensureRow(opt);
      // textContent (never innerHTML) so labels can't inject markup
      row.name.textContent = opt.label;
      row.stats.textContent = opt.votes + ' (' + opt.percentage.toFixed(1) + '%)';
      row.fill.style.width = opt.percentage + '%';
    });
    totalEl.textContent = results.total + (results.total === 1 ? ' vote' : ' votes');
  }

  // Connect straight over WebSocket (skip the default long-polling handshake).
  var socket = io({ transports: ['websocket'] });
  socket.on('connect', function () {
    connEl.textContent = 'Live';
    connEl.className = 'connection online';
  });
  socket.on('disconnect', function () {
    connEl.textContent = 'Disconnected, reconnecting\u2026';
    connEl.className = 'connection offline';
  });
  socket.on('results', render);
})();
