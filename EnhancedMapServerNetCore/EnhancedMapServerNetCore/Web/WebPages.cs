namespace EnhancedMapServerNetCore.Web
{
    internal static class WebPages
    {
        private const string SharedStyle = """
            :root { color-scheme: dark; --bg:#101418; --panel:#171d23; --panel2:#1e262e; --border:#2c3742; --text:#e6edf3; --muted:#93a1af; --accent:#4db6ac; --accent2:#37867f; --danger:#e06c75; --warn:#e5c07b; --ok:#98c379; }
            * { box-sizing: border-box; }
            body { margin:0; font-family: ui-sans-serif, system-ui, -apple-system, "Segoe UI", Roboto, sans-serif; background:var(--bg); color:var(--text); font-size:14px; }
            header { display:flex; align-items:center; justify-content:space-between; gap:12px; padding:16px 22px; background:var(--panel); border-bottom:1px solid var(--border); flex-wrap:wrap; }
            header h1 { margin:0; font-size:19px; font-weight:650; letter-spacing:.2px; }
            header .right { display:flex; align-items:center; gap:10px; flex-wrap:wrap; }
            .container { max-width:1180px; margin:0 auto; padding:22px; }
            .card { background:var(--panel); border:1px solid var(--border); border-radius:10px; padding:18px; margin-bottom:18px; }
            .card h2 { margin:0 0 14px; font-size:15px; font-weight:650; }
            button { background:var(--accent2); color:#fff; border:0; border-radius:6px; padding:8px 13px; font:inherit; font-weight:600; cursor:pointer; }
            button:hover { background:var(--accent); }
            button.secondary { background:var(--panel2); border:1px solid var(--border); color:var(--text); }
            button.secondary:hover { border-color:var(--accent); background:#25303a; }
            button.danger { background:#7d2f36; }
            button.danger:hover { background:var(--danger); color:#181818; }
            button.small { padding:5px 9px; font-size:12px; }
            button:disabled { opacity:.55; cursor:default; }
            input, select, textarea { width:100%; background:#0e1317; color:var(--text); border:1px solid var(--border); border-radius:6px; padding:8px 10px; font:inherit; }
            input:focus, select:focus, textarea:focus { outline:2px solid var(--accent2); outline-offset:0; border-color:var(--accent2); }
            input[type=checkbox] { width:auto; accent-color:var(--accent); }
            label { display:block; color:var(--muted); font-size:12px; margin-bottom:5px; }
            .grid { display:grid; grid-template-columns:repeat(auto-fit, minmax(210px, 1fr)); gap:14px; }
            .field { min-width:0; }
            .check { display:flex; align-items:center; gap:9px; color:var(--text); padding-top:22px; }
            .check label { margin:0; color:var(--text); font-size:14px; }
            .hint { color:var(--muted); font-size:12px; margin-top:8px; line-height:1.45; }
            .error { color:var(--danger); min-height:18px; margin-top:10px; font-size:13px; }
            .success { color:var(--ok); }
            .login-wrap { min-height:100vh; display:flex; align-items:center; justify-content:center; padding:20px; }
            .login { width:100%; max-width:400px; }
            .login h1 { margin:0 0 8px; font-size:22px; }
            .login p { margin:0 0 18px; color:var(--muted); line-height:1.5; }
            .login button { width:100%; margin-top:14px; }
            .hidden { display:none !important; }
            .stats { display:grid; grid-template-columns:repeat(auto-fit, minmax(150px, 1fr)); gap:12px; margin-bottom:18px; }
            .stat { background:var(--panel); border:1px solid var(--border); border-radius:10px; padding:14px; }
            .stat .value { font-size:24px; font-weight:700; color:var(--accent); }
            .stat .label { color:var(--muted); font-size:12px; margin-top:3px; }
            .table-wrap { overflow-x:auto; }
            table { width:100%; border-collapse:collapse; font-size:13px; }
            th, td { text-align:left; padding:8px 9px; border-bottom:1px solid var(--border); white-space:nowrap; }
            th { color:var(--muted); font-weight:600; font-size:12px; }
            tr:last-child td { border-bottom:0; }
            .actions { display:flex; gap:6px; flex-wrap:wrap; }
            .pill { display:inline-block; padding:2px 8px; border-radius:99px; font-size:11px; font-weight:650; background:var(--panel2); border:1px solid var(--border); }
            .pill.online { color:var(--ok); border-color:#3d5c37; }
            .pill.offline { color:var(--muted); }
            .pill.banned { color:var(--danger); border-color:#6b353b; }
            .pill.admin { color:var(--warn); }
            .toast { position:fixed; right:18px; bottom:18px; background:#24313b; border:1px solid var(--accent2); color:var(--text); padding:11px 15px; border-radius:8px; box-shadow:0 8px 24px rgba(0,0,0,.35); max-width:360px; z-index:50; }
            .toast.err { border-color:var(--danger); }
            .inline-form { display:flex; gap:10px; flex-wrap:wrap; align-items:end; margin-top:14px; }
            .inline-form .field { flex:1 1 170px; }
            .tabs { display:flex; gap:8px; margin-bottom:16px; flex-wrap:wrap; }
            .tabs button { background:var(--panel); border:1px solid var(--border); color:var(--muted); }
            .tabs button.active { background:var(--accent2); border-color:var(--accent2); color:#fff; }
            .muted { color:var(--muted); }
            """;

        public const string SetupHtml = """
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>EnhancedMap Server - Browser Setup</title>
            <style>
            """ + SharedStyle + """
            </style>
            </head>
            <body>
            <div id="loginView" class="login-wrap">
              <div class="card login">
                <h1>EnhancedMap Server Setup</h1>
                <p>Enter the setup password printed in the server console to continue.</p>
                <form id="loginForm">
                  <label for="setupPassword">Setup password</label>
                  <input id="setupPassword" type="password" autocomplete="off" autofocus required>
                  <div id="loginError" class="error"></div>
                  <button type="submit">Unlock setup</button>
                </form>
              </div>
            </div>

            <div id="setupView" class="hidden">
              <header>
                <h1>EnhancedMap Server Setup</h1>
                <div class="right"><span class="muted">Complete the form to create Data/Server.xml, Rooms.xml and Accounts.xml</span></div>
              </header>
              <div class="container">
                <form id="setupForm">
                  <div id="serverCard" class="card">
                    <h2>Server settings</h2>
                    <div class="grid">
                      <div class="field"><label for="port">Server port</label><input id="port" type="number" min="1" max="65535" value="8887" required></div>
                      <div class="field"><label for="kickTimer">Kick timer (seconds)</label><input id="kickTimer" type="number" min="1" value="15" required></div>
                      <div class="field"><label for="credentialsSystem">Credentials system</label><select id="credentialsSystem"><option value="0">Username + password</option><option value="1">Password only</option></select></div>
                      <div class="field"><label for="maxSimultaneous">Max simultaneous connections per user</label><input id="maxSimultaneous" type="number" min="1" max="65535" value="10" required></div>
                      <div class="field"><label for="maxActive">Max active connections</label><input id="maxActive" type="number" min="1" max="65535" value="1000" required></div>
                      <div class="field check"><input id="autoCreate" type="checkbox"><label for="autoCreate">Auto-create accounts on first connect</label></div>
                    </div>
                  </div>

                  <div id="roomCard" class="card">
                    <h2>Room settings</h2>
                    <div class="grid">
                      <div class="field"><label for="roomName">Room name</label><input id="roomName" type="text" value="General" required></div>
                      <div class="field"><label for="roomPassword">Room password (password-only mode)</label><input id="roomPassword" type="password" value="" autocomplete="new-password"></div>
                    </div>
                  </div>

                  <div id="adminCard" class="card">
                    <h2>Administrator account</h2>
                    <div class="grid">
                      <div class="field"><label for="adminUsername">Username (max 16 chars)</label><input id="adminUsername" type="text" maxlength="16" required></div>
                      <div class="field"><label for="adminPassword">Password (max 16 chars)</label><input id="adminPassword" type="password" maxlength="16" autocomplete="new-password" required></div>
                      <div class="field"><label for="adminLevel">Account level</label><select id="adminLevel"><option value="0">Normal</option><option value="1">RoomAdmin</option><option value="2" selected>ServerAdmin</option></select></div>
                      <div class="field"><label for="adminRoom">Room</label><input id="adminRoom" type="text" value="General" list="roomList" required><datalist id="roomList"></datalist></div>
                    </div>
                    <div class="hint">Usernames and passwords cannot contain whitespace or the characters &lt; &gt; : " / \ | ? *</div>
                  </div>

                  <div class="card">
                    <h2>Web dashboard</h2>
                    <div class="grid">
                      <div class="field check"><input id="webDashboardEnabled" type="checkbox"><label for="webDashboardEnabled">Enable web-based dashboard while running</label></div>
                      <div class="field"><label for="webDashboardPort">Dashboard port</label><input id="webDashboardPort" type="number" min="1" max="65535" value="8888" required></div>
                    </div>
                    <div class="hint">When enabled, a password for the dashboard is generated and printed in the server console each time the server starts.</div>
                  </div>

                  <div id="setupError" class="error"></div>
                  <button type="submit" id="submitBtn">Save configuration and start server</button>
                </form>
              </div>
            </div>

            <div id="doneView" class="hidden login-wrap">
              <div class="card login">
                <h1 class="success">Configuration saved</h1>
                <p>The server is starting now. You can close this page. If the web dashboard is enabled, its address and password will be printed in the server console.</p>
              </div>
            </div>

            <script>
            const $ = id => document.getElementById(id);
            async function request(path, body) {
              const res = await fetch(path, body === undefined ? {} : {
                method: 'POST', headers: {'Content-Type': 'application/json'}, body: JSON.stringify(body)
              });
              let data = {};
              try { data = await res.json(); } catch (e) {}
              if (!res.ok || data.ok === false) throw new Error(data.error || 'Request failed.');
              return data;
            }
            function hideCard(id) {
              const card = $(id);
              card.classList.add('hidden');
              card.querySelectorAll('input, select').forEach(el => el.required = false);
            }
            async function loadDefaults() {
              try {
                const data = await request('/api/setup/options');
                const o = data.options;
                $('port').value = o.port;
                $('kickTimer').value = o.kickTimer;
                $('credentialsSystem').value = o.credentialsSystem;
                $('maxSimultaneous').value = o.maxSimultaneousConnections;
                $('maxActive').value = o.maxActiveConnections;
                $('autoCreate').checked = o.autoCreateAccounts;
                $('roomName').value = o.roomName;
                $('adminRoom').value = o.needsRooms ? o.roomName : (o.rooms[0] || o.roomName);
                $('roomList').innerHTML = (o.rooms || []).map(r => `<option value="${r.replace(/&/g,'&amp;').replace(/"/g,'&quot;').replace(/</g,'&lt;').replace(/>/g,'&gt;')}"></option>`).join('');
                $('webDashboardEnabled').checked = o.webDashboardEnabled;
                $('webDashboardPort').value = o.webDashboardPort;
                if (!o.needsServer) hideCard('serverCard');
                if (!o.needsRooms) hideCard('roomCard');
                if (!o.needsAccounts) hideCard('adminCard');
              } catch (e) {}
            }
            async function checkSession() {
              try {
                const data = await request('/api/setup/session');
                if (data.authenticated) {
                  $('loginView').classList.add('hidden');
                  $('setupView').classList.remove('hidden');
                  loadDefaults();
                }
              } catch (e) {}
            }
            $('loginForm').addEventListener('submit', async e => {
              e.preventDefault();
              $('loginError').textContent = '';
              try {
                await request('/api/login', {password: $('setupPassword').value});
                $('loginView').classList.add('hidden');
                $('setupView').classList.remove('hidden');
                loadDefaults();
              } catch (err) {
                $('loginError').textContent = err.message;
              }
            });
            $('setupForm').addEventListener('submit', async e => {
              e.preventDefault();
              $('setupError').textContent = '';
              $('submitBtn').disabled = true;
              const payload = {
                port: parseInt($('port').value, 10),
                kickTimer: parseInt($('kickTimer').value, 10),
                credentialsSystem: parseInt($('credentialsSystem').value, 10),
                maxSimultaneousConnections: parseInt($('maxSimultaneous').value, 10),
                maxActiveConnections: parseInt($('maxActive').value, 10),
                autoCreateAccounts: $('autoCreate').checked,
                roomName: $('roomName').value,
                roomPassword: $('roomPassword').value,
                adminUsername: $('adminUsername').value,
                adminPassword: $('adminPassword').value,
                adminLevel: parseInt($('adminLevel').value, 10),
                adminRoom: $('adminRoom').value,
                webDashboardEnabled: $('webDashboardEnabled').checked,
                webDashboardPort: parseInt($('webDashboardPort').value, 10)
              };
              try {
                await request('/api/setup', payload);
                $('setupView').classList.add('hidden');
                $('doneView').classList.remove('hidden');
              } catch (err) {
                $('setupError').textContent = err.message;
                $('submitBtn').disabled = false;
              }
            });
            checkSession();
            </script>
            </body>
            </html>
            """;

        public const string DashboardHtml = """
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>EnhancedMap Server Dashboard</title>
            <style>
            """ + SharedStyle + """
            </style>
            </head>
            <body>
            <div id="loginView" class="login-wrap hidden">
              <div class="card login">
                <h1>EnhancedMap Server Dashboard</h1>
                <p>Enter the dashboard password printed in the server console.</p>
                <form id="loginForm">
                  <label for="password">Dashboard password</label>
                  <input id="password" type="password" autocomplete="off" autofocus required>
                  <div id="loginError" class="error"></div>
                  <button type="submit">Sign in</button>
                </form>
              </div>
            </div>

            <div id="appView" class="hidden">
              <header>
                <h1>EnhancedMap Server Dashboard</h1>
                <div class="right">
                  <span id="refreshLabel" class="muted">Loading...</span>
                  <button class="secondary small" id="saveAllBtn">Save all data</button>
                  <button class="secondary small" id="logoutBtn">Log out</button>
                </div>
              </header>
              <div class="container">
                <div class="stats">
                  <div class="stat"><div class="value" id="statOnline">0</div><div class="label">Online users</div></div>
                  <div class="stat"><div class="value" id="statRooms">0</div><div class="label">Rooms</div></div>
                  <div class="stat"><div class="value" id="statAccounts">0</div><div class="label">Accounts</div></div>
                  <div class="stat"><div class="value" id="statConnections">0</div><div class="label">Active connections</div></div>
                  <div class="stat"><div class="value" id="statPort">-</div><div class="label">Server port</div></div>
                </div>

                <div class="tabs">
                  <button type="button" data-tab="users" class="active">Online users</button>
                  <button type="button" data-tab="rooms">Rooms</button>
                  <button type="button" data-tab="accounts">Accounts</button>
                  <button type="button" data-tab="settings">Settings</button>
                </div>

                <div id="tab-users" class="tab">
                  <div class="card">
                    <h2>Online users</h2>
                    <div class="table-wrap">
                      <table>
                        <thead><tr><th>User</th><th>Room</th><th>Level</th><th>Address</th><th>Position</th><th>Actions</th></tr></thead>
                        <tbody id="usersBody"></tbody>
                      </table>
                    </div>
                  </div>
                  <div class="card">
                    <h2>Broadcast message</h2>
                    <form id="broadcastForm" class="inline-form">
                      <div class="field"><label for="broadcastMessage">Message to all connected users</label><input id="broadcastMessage" type="text" maxlength="200" required></div>
                      <button type="submit">Send</button>
                    </form>
                  </div>
                </div>

                <div id="tab-rooms" class="tab hidden">
                  <div class="card">
                    <h2>Rooms</h2>
                    <div class="table-wrap">
                      <table>
                        <thead><tr><th>Name</th><th>Online</th><th>Accounts</th><th>Password</th><th>Actions</th></tr></thead>
                        <tbody id="roomsBody"></tbody>
                      </table>
                    </div>
                  </div>
                  <div class="card">
                    <h2>Add room</h2>
                    <form id="addRoomForm" class="inline-form">
                      <div class="field"><label for="newRoomName">Room name</label><input id="newRoomName" type="text" required></div>
                      <div class="field"><label for="newRoomPassword">Password (optional)</label><input id="newRoomPassword" type="password" autocomplete="new-password"></div>
                      <button type="submit">Add room</button>
                    </form>
                  </div>
                </div>

                <div id="tab-accounts" class="tab hidden">
                  <div class="card">
                    <h2>Accounts</h2>
                    <div class="table-wrap">
                      <table>
                        <thead><tr><th>Username</th><th>Room</th><th>Level</th><th>Status</th><th>Online</th><th>Actions</th></tr></thead>
                        <tbody id="accountsBody"></tbody>
                      </table>
                    </div>
                  </div>
                  <div class="card">
                    <h2>Add account</h2>
                    <form id="addAccountForm" class="inline-form">
                      <div class="field"><label for="newAccountName">Username</label><input id="newAccountName" type="text" maxlength="16" required></div>
                      <div class="field"><label for="newAccountPassword">Password</label><input id="newAccountPassword" type="password" maxlength="16" autocomplete="new-password" required></div>
                      <div class="field"><label for="newAccountRoom">Room</label><select id="newAccountRoom"></select></div>
                      <div class="field"><label for="newAccountLevel">Level</label><select id="newAccountLevel"><option value="0">Normal</option><option value="1">RoomAdmin</option><option value="2">ServerAdmin</option></select></div>
                      <button type="submit">Add account</button>
                    </form>
                  </div>
                </div>

                <div id="tab-settings" class="tab hidden">
                  <div class="card">
                    <h2>Server settings</h2>
                    <form id="settingsForm">
                      <div class="grid">
                        <div class="field"><label for="setPort">Server port</label><input id="setPort" type="number" min="1" max="65535" required></div>
                        <div class="field"><label for="setKickTimer">Kick timer (seconds)</label><input id="setKickTimer" type="number" min="1" required></div>
                        <div class="field"><label for="setCredentials">Credentials system</label><select id="setCredentials"><option value="0">Username + password</option><option value="1">Password only</option></select></div>
                        <div class="field"><label for="setMaxSimultaneous">Max simultaneous connections per user</label><input id="setMaxSimultaneous" type="number" min="1" max="65535" required></div>
                        <div class="field"><label for="setMaxActive">Max active connections</label><input id="setMaxActive" type="number" min="1" max="65535" required></div>
                        <div class="field check"><input id="setAutoCreate" type="checkbox"><label for="setAutoCreate">Auto-create accounts on first connect</label></div>
                        <div class="field check"><input id="setDashboardEnabled" type="checkbox"><label for="setDashboardEnabled">Enable web dashboard</label></div>
                        <div class="field"><label for="setDashboardPort">Web dashboard port</label><input id="setDashboardPort" type="number" min="1" max="65535" required></div>
                      </div>
                      <div class="hint">Changing the server port or web dashboard port/enabled state requires a server restart. The dashboard password is generated each time the server starts and printed in the console.</div>
                      <div class="error" id="settingsError"></div>
                      <button type="submit" style="margin-top:10px">Save settings</button>
                    </form>
                  </div>
                </div>
              </div>
            </div>

            <div id="toast" class="toast hidden"></div>

            <script>
            const $ = id => document.getElementById(id);
            let settingsFilled = false;
            let currentState = null;
            let toastTimer = null;

            function esc(value) {
              return String(value === null || value === undefined ? '' : value).replace(/[&<>"']/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
            }
            function jsArg(value) {
              return esc(JSON.stringify(String(value)));
            }
            function levelName(level) {
              return level === 2 ? 'ServerAdmin' : level === 1 ? 'RoomAdmin' : 'Normal';
            }
            function showToast(message, isError) {
              const el = $('toast');
              el.textContent = message;
              el.className = 'toast' + (isError ? ' err' : '');
              clearTimeout(toastTimer);
              toastTimer = setTimeout(() => el.classList.add('hidden'), 3500);
            }
            function showLogin() {
              $('appView').classList.add('hidden');
              $('loginView').classList.remove('hidden');
              settingsFilled = false;
            }
            async function api(path, body, method) {
              const opts = {method: method || (body === undefined ? 'GET' : 'POST'), headers: {}};
              if (body !== undefined) {
                opts.headers['Content-Type'] = 'application/json';
                opts.body = JSON.stringify(body);
              }
              const res = await fetch(path, opts);
              if (res.status === 401) {
                showLogin();
                throw new Error('Session expired. Please sign in again.');
              }
              let data = {};
              try { data = await res.json(); } catch (e) {}
              if (!res.ok || data.ok === false) throw new Error(data.error || 'Request failed.');
              return data;
            }

            $('loginForm').addEventListener('submit', async e => {
              e.preventDefault();
              $('loginError').textContent = '';
              try {
                await api('/api/login', {password: $('password').value});
                $('password').value = '';
                $('loginView').classList.add('hidden');
                $('appView').classList.remove('hidden');
                await refresh(true);
              } catch (err) {
                $('loginError').textContent = err.message;
              }
            });
            $('logoutBtn').addEventListener('click', async () => {
              try { await api('/api/logout', {}, 'POST'); } catch (e) {}
              showLogin();
            });
            $('saveAllBtn').addEventListener('click', async () => {
              try { await api('/api/save', {}); showToast('All data saved.'); } catch (err) { showToast(err.message, true); }
            });

            document.querySelectorAll('.tabs button').forEach(btn => {
              btn.addEventListener('click', () => {
                document.querySelectorAll('.tabs button').forEach(b => b.classList.remove('active'));
                btn.classList.add('active');
                document.querySelectorAll('.tab').forEach(t => t.classList.add('hidden'));
                $('tab-' + btn.dataset.tab).classList.remove('hidden');
              });
            });

            function renderState(state) {
              currentState = state;
              const s = state.server;
              $('statOnline').textContent = state.onlineUsers.length;
              $('statRooms').textContent = state.rooms.length;
              $('statAccounts').textContent = state.accounts.length;
              $('statConnections').textContent = s.activeConnections;
              $('statPort').textContent = s.port;
              $('refreshLabel').textContent = 'Updated ' + new Date().toLocaleTimeString();

              if (!settingsFilled) {
                $('setPort').value = s.port;
                $('setKickTimer').value = s.kickTimer;
                $('setCredentials').value = s.credentialsSystem;
                $('setMaxSimultaneous').value = s.maxSimultaneousConnections;
                $('setMaxActive').value = s.maxActiveConnections;
                $('setAutoCreate').checked = s.autoCreateAccounts;
                $('setDashboardEnabled').checked = s.webDashboardEnabled;
                $('setDashboardPort').value = s.webDashboardPort;
                settingsFilled = true;
              }

              const usersBody = $('usersBody');
              if (state.onlineUsers.length === 0) {
                usersBody.innerHTML = '<tr><td colspan="6" class="muted">No users online.</td></tr>';
              } else {
                usersBody.innerHTML = state.onlineUsers.map(u => `<tr>
                  <td>${esc(u.name)}</td>
                  <td>${esc(u.room)}</td>
                  <td><span class="pill ${u.level === 2 ? 'admin' : ''}">${esc(levelName(u.level))}</span></td>
                  <td>${esc(u.address || '-')}</td>
                  <td>${u.hasPosition ? esc(u.map + ' · ' + u.x + ', ' + u.y) : '<span class="muted">-</span>'}</td>
                  <td><div class="actions">
                    <button class="secondary small" onclick="kickUser(${jsArg(u.name)})">Kick</button>
                    <button class="danger small" onclick="banUser(${jsArg(u.name)})">Ban</button>
                  </div></td>
                </tr>`).join('');
              }

              const roomsBody = $('roomsBody');
              if (state.rooms.length === 0) {
                roomsBody.innerHTML = '<tr><td colspan="5" class="muted">No rooms.</td></tr>';
              } else {
                roomsBody.innerHTML = state.rooms.map(r => `<tr>
                  <td>${esc(r.name)}</td>
                  <td>${r.online}</td>
                  <td>${r.accounts}</td>
                  <td>${r.password ? esc(r.password) : '<span class="muted">(none)</span>'}</td>
                  <td><div class="actions">
                    <button class="secondary small" onclick="setRoomPassword(${jsArg(r.name)})">Set password</button>
                    ${r.name === 'General' ? '' : `<button class="danger small" onclick="removeRoom(${jsArg(r.name)})">Remove</button>`}
                  </div></td>
                </tr>`).join('');
              }

              const roomSelect = $('newAccountRoom');
              const previous = roomSelect.value;
              roomSelect.innerHTML = state.rooms.map(r => `<option value="${esc(r.name)}">${esc(r.name)}</option>`).join('');
              if (previous && state.rooms.some(r => r.name === previous)) roomSelect.value = previous;

              const accountsBody = $('accountsBody');
              if (state.accounts.length === 0) {
                accountsBody.innerHTML = '<tr><td colspan="6" class="muted">No accounts.</td></tr>';
              } else {
                accountsBody.innerHTML = state.accounts.map(a => {
                  const roomOptions = state.rooms.map(r => `<option value="${esc(r.name)}" ${r.name === a.room ? 'selected' : ''}>${esc(r.name)}</option>`).join('');
                  const levelOptions = [0,1,2].map(l => `<option value="${l}" ${l === a.level ? 'selected' : ''}>${levelName(l)}</option>`).join('');
                  return `<tr>
                    <td>${esc(a.name)}</td>
                    <td><select onchange="setAccountRoom(${jsArg(a.name)}, this.value)" style="min-width:120px">${roomOptions}</select></td>
                    <td><select onchange="setAccountLevel(${jsArg(a.name)}, this.value)" style="min-width:120px">${levelOptions}</select></td>
                    <td>${a.banned ? '<span class="pill banned">Banned</span>' : a.kicked ? '<span class="pill banned">Kicked</span>' : '<span class="pill online">Enabled</span>'}</td>
                    <td>${a.online ? '<span class="pill online">Online</span>' : '<span class="pill offline">Offline</span>'}</td>
                    <td><div class="actions">
                      <button class="secondary small" onclick="setAccountPassword(${jsArg(a.name)})">Password</button>
                      ${a.online ? `<button class="secondary small" onclick="kickUser(${jsArg(a.name)})">Kick</button>` : ''}
                      ${a.banned
                        ? `<button class="secondary small" onclick="accountAction('enable', ${jsArg(a.name)})">Enable</button>`
                        : `<button class="danger small" onclick="accountAction('ban', ${jsArg(a.name)})">Ban</button>`}
                      <button class="danger small" onclick="accountAction('remove', ${jsArg(a.name)})">Remove</button>
                    </div></td>
                  </tr>`;
                }).join('');
              }
            }

            async function refresh(fillSettings) {
              try {
                if (fillSettings) settingsFilled = false;
                const state = await api('/api/state');
                $('loginView').classList.add('hidden');
                $('appView').classList.remove('hidden');
                renderState(state);
              } catch (err) {
                if ($('appView').classList.contains('hidden')) return;
                $('refreshLabel').textContent = 'Refresh failed';
              }
            }

            $('settingsForm').addEventListener('submit', async e => {
              e.preventDefault();
              $('settingsError').textContent = '';
              const payload = {
                port: parseInt($('setPort').value, 10),
                kickTimer: parseInt($('setKickTimer').value, 10),
                credentialsSystem: parseInt($('setCredentials').value, 10),
                maxSimultaneousConnections: parseInt($('setMaxSimultaneous').value, 10),
                maxActiveConnections: parseInt($('setMaxActive').value, 10),
                autoCreateAccounts: $('setAutoCreate').checked,
                webDashboardEnabled: $('setDashboardEnabled').checked,
                webDashboardPort: parseInt($('setDashboardPort').value, 10)
              };
              try {
                const result = await api('/api/settings', payload);
                showToast(result.message || 'Settings saved.');
                await refresh(false);
              } catch (err) {
                $('settingsError').textContent = err.message;
              }
            });

            $('broadcastForm').addEventListener('submit', async e => {
              e.preventDefault();
              try {
                const result = await api('/api/broadcast', {message: $('broadcastMessage').value});
                $('broadcastMessage').value = '';
                showToast(result.message || 'Message sent.');
              } catch (err) { showToast(err.message, true); }
            });

            $('addRoomForm').addEventListener('submit', async e => {
              e.preventDefault();
              try {
                await api('/api/rooms/add', {name: $('newRoomName').value, password: $('newRoomPassword').value});
                $('newRoomName').value = '';
                $('newRoomPassword').value = '';
                showToast('Room added.');
                await refresh(false);
              } catch (err) { showToast(err.message, true); }
            });

            $('addAccountForm').addEventListener('submit', async e => {
              e.preventDefault();
              try {
                await api('/api/accounts/add', {
                  name: $('newAccountName').value,
                  password: $('newAccountPassword').value,
                  room: $('newAccountRoom').value,
                  level: parseInt($('newAccountLevel').value, 10)
                });
                $('newAccountName').value = '';
                $('newAccountPassword').value = '';
                showToast('Account added.');
                await refresh(false);
              } catch (err) { showToast(err.message, true); }
            });

            async function action(path, payload, successMessage) {
              try {
                const result = await api(path, payload);
                showToast(result.message || successMessage);
                await refresh(false);
              } catch (err) { showToast(err.message, true); }
            }
            async function kickUser(name) {
              if (!confirm('Kick user "' + name + '"?')) return;
              await action('/api/users/kick', {name});
            }
            async function banUser(name) {
              if (!confirm('Ban account "' + name + '" and disconnect them?')) return;
              await action('/api/accounts/ban', {name});
            }
            async function accountAction(kind, name) {
              if (kind === 'remove' && !confirm('Remove account "' + name + '"? This cannot be undone.')) return;
              if (kind === 'ban' && !confirm('Ban account "' + name + '"? ')) return;
              await action('/api/accounts/' + kind, {name});
            }
            async function setAccountPassword(name) {
              const password = prompt('New password for "' + name + '" (max 16 chars):');
              if (password === null) return;
              await action('/api/accounts/password', {name, password});
            }
            async function setAccountRoom(name, room) {
              await action('/api/accounts/room', {name, room}, 'Account room updated.');
            }
            async function setAccountLevel(name, level) {
              await action('/api/accounts/level', {name, level: parseInt(level, 10)}, 'Account level updated.');
            }
            async function setRoomPassword(name) {
              const password = prompt('Room password for "' + name + '" (leave empty to clear):');
              if (password === null) return;
              await action('/api/rooms/password', {name, password});
            }
            async function removeRoom(name) {
              if (!confirm('Remove room "' + name + '"?')) return;
              await action('/api/rooms/remove', {name});
            }

            async function start() {
              try {
                const auth = await api('/api/session');
                if (!auth.authenticated) {
                  showLogin();
                  return;
                }
                $('loginView').classList.add('hidden');
                $('appView').classList.remove('hidden');
                await refresh(true);
                setInterval(() => {
                  if (!$('appView').classList.contains('hidden')) refresh(false);
                }, 4000);
              } catch (err) {
                showLogin();
              }
            }
            start();
            </script>
            </body>
            </html>
            """;
    }
}
