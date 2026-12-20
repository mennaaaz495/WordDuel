# Word Duel online server

## Local and remote play

Use Python 3.12 or newer. The server has no third-party Python dependencies. Run `run_server.bat` on Windows or `sh run_server.sh` on macOS and Linux from this directory. The default address is `http://127.0.0.1:8766`. Pass `--bind 0.0.0.0` to accept LAN connections, and give the other player the host's LAN address. For internet play, use the HTTPS address of your deployment.

1. Both players enter the same address in the game's Settings.
2. One player chooses **Create Online Room** and shares the eight-character room code.
3. The second player chooses **Join Room** with that code.
4. If the server administrator provided an API token, both players enter it in Settings for the current game session.

In Unity Editor, the project can start a local Python server on Play for the default localhost address. If an older server already occupies port 8766, the Editor can choose another loopback port from 8767 through 8770 and displays the address in Settings. Use that same address when joining from a second local client. Standalone **Play vs Computer** uses the C# server inside the game, so it runs without Python or internet access. On Windows the whole-word practice uses installed Windows English speech. On macOS it uses the local Samantha voice as a reference for audio matching. Syllable examples are bundled. Unity WebGL builds cannot record through the Unity Microphone API. Use a desktop build when recording is required.

## Deploy

Build the Docker image with the Unity Assets directory as the build context, including Resources/Language. The container binds to `0.0.0.0`. It uses the `PORT` environment variable, which defaults to 8766. The public check is `GET /health`. Keep one instance per deployment. Rooms, recordings and reconnect tokens live in process memory, so restarting or deploying clears active matches. Multiple replicas do not share rooms.

```sh
docker build -t word-duel -f Scripts/Server/Dockerfile .
docker run -d --name word-duel --restart unless-stopped -p 127.0.0.1:8766:8766 word-duel
curl http://127.0.0.1:8766/health
```

- **Render**. Create one Docker Web Service. Set the service root to `Assets` and the Dockerfile path to `Scripts/Server/Dockerfile` when deploying the whole Unity repository, and set the health check to `/health`. Use the HTTPS service address in the game. [Render web services](https://render.com/docs/web-services) · [Health checks](https://render.com/docs/health-checks)
- **Railway**. Use the same Assets root and Dockerfile path as Render. Generate a public domain, configure the health check as `/health`, and use the HTTPS address in the game. [Public networking](https://docs.railway.com/networking/public-networking) · [Health checks](https://docs.railway.com/deployments/healthchecks)
- **Fly.io**. Run `fly launch --no-deploy` from the Assets directory with the Dockerfile path set to Scripts/Server/Dockerfile. Set `[http_service]` to use `internal_port = 8766` and `force_https = true`, add an HTTP check for `/health`, then run `fly deploy` and `fly scale count 1`. Keep the machine running while matches are expected. [Fly app configuration](https://docs.fly.io/reference/configuration)

### VPS with HTTPS

Point a DNS name at the VPS and open ports 80 and 443. Keep the Python port accessible only to the reverse proxy. The Docker example binds the published port to loopback. For a direct Python deployment, the run scripts use loopback by default.

Example Caddyfile for automatic HTTPS. The explicit response timeout gives the server time to finish the longest requests. [Caddy automatic HTTPS](https://caddyserver.com/docs/automatic-https) · [Reverse proxy options](https://caddyserver.com/docs/caddyfile/directives/reverse_proxy)

```caddyfile
duel.example.com {
    reverse_proxy 127.0.0.1:8766 {
        header_up X-Real-IP {remote_host}
        transport http {
            response_header_timeout 65s
        }
    }
}
```

For nginx, use an HTTPS server block with the certificate and private-key paths provisioned for your domain. Set `client_max_body_size 650k;` on that server block and add the following location. Redirect HTTP to HTTPS in a separate server block. [nginx proxy module](https://nginx.org/en/docs/http/ngx_http_proxy_module.html)

```nginx
location / {
    proxy_pass http://127.0.0.1:8766;
    proxy_http_version 1.1;
    proxy_set_header Host $host;
    proxy_set_header X-Real-IP $remote_addr;
    proxy_read_timeout 65s;
    proxy_buffering off;
}
```

Set `DUEL_TRUSTED_PROXIES` to the actual proxy IP when it overwrites `X-Real-IP`. For a proxy and Python server on the same host without containers this is usually `127.0.0.1`. In containers use the verified proxy or gateway IP. Otherwise, limits apply to the immediate peer and forwarded IPs are ignored.

### Server configuration

| Variable | Default | Effect |
| --- | --- | --- |
| `DUEL_BIND`, `PORT` | `127.0.0.1`, `8766` | Listener. Docker binds on all interfaces inside the container. |
| `DUEL_ASK_SECONDS`, `DUEL_CHALLENGE_SECONDS` | `60`, `120` | Ask and challenge clocks. Set either to 0 to disable that clock. |
| `DUEL_TIMEOUT_PENALTY` | `1` | Timer expiry passes the turn. Set to 0 to remove the point penalty. |
| `DUEL_ROOM_TTL` | `1800` | Inactive rooms expire after 30 minutes. |
| `DUEL_MAX_ROOMS`, `DUEL_MAX_CLIENTS` | `100`, `256` | Bounds on rooms and HTTP worker slots. |
| `DUEL_RATE_PER_MINUTE` | `120` | Per-IP request rate with a burst allowance. |
| `DUEL_ALLOWED_ORIGINS` | Empty | Comma-separated browser origins for CORS. Configure the exact game origin for WebGL. |
| `DUEL_API_TOKEN` | Empty | Optional shared bearer token for private servers. The game accepts it for the running session. |
| `DUEL_TRUSTED_PROXIES` | Empty | Comma-separated immediate proxy IPs allowed to supply `X-Real-IP`. |

Peer review requires no external services. The existing optional AI mode sends writing and submitted audio to the configured provider only when explicitly enabled. Keep the API key server-side.

### Protocol and local checks

The client sends `state` with its last room `version` and `wait: true`. A changed state wakes the request promptly. An unchanged long poll ends with HTTP 204 after up to 25 seconds. Short polling uses the same version and HTTP 204 contract. Review recordings use a separate authenticated `audio` action and an ID based on the recording's SHA-256 hash and challenge ID. The client retains the downloaded recording while that review is active.

A player is marked disconnected after the server stops hearing heartbeats. Their 60-second grace period begins when marked disconnected. The turn clock pauses during that grace period. The same room token resumes the existing match within the grace period.

Run `python -m unittest discover -s . -p "test_*.py"` in this directory for game rules and loopback HTTP tests.


## Optional sentence explanations

Leave DUEL_TEXT_TEACHER unset for offline rules only. To enable the button for consenting players in private online rooms, set DUEL_TEXT_TEACHER=1, GEMINI_API_KEY and DUEL_API_TOKEN in the backend environment only. The client uses only the separate server access token, entered in Settings. Use HTTPS outside loopback. Keep the existing cloud audio option off. Do not enable free-tier text processing for a child audience without checking provider eligibility, consent and privacy requirements. Do not put credentials in Assets, Docker layers or Git.

In Final, open Sentences and wait for local checks. Ask Gemini shows a disclosure. Send sentence sends the current sentence via the server to Google with no game identifiers in Google's prompt. Only short English text is accepted. No recording goes to this endpoint. Advice never changes a turn, points or submission. Fix it edits a draft. The player still submits. Each seat has a 10-second cooldown and up to eight cached responses per room, held in memory. If the service is unavailable, local notes remain. Use the provider project quotas to bound total usage across rooms.
