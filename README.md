![alt text](DuckSoup.png)

# DuckSoup

## What is DuckSoup?

DuckSoup is a C# packet filter for v188 Silkroad Online. The main focus is on quality, maintainability and stability.
The base is fully written by myself with some help of friends and google. The only part I got inspired from was the
PacketHandler part which has some links to Chernobyls PacketHandler.

Why is DuckSoup so special? It uses `.NET 10.0 (C#14)` which is by far more porefull, advanced and it can be used on Linux for
some extra performance and security! Also DuckSoup is developed under the concept "quality over quantity".


## Production panel & secure auth cookies

DuckSoup includes a built-in operations panel at `/panel` designed for live filter control workflows:

- Login with panel credentials using the existing `/api/v1/auth/login` flow.
- Bootstrap endpoint `/api/v1/panel/bootstrap` for loading overview + services + managed settings in one call.
- Service control endpoints:
  - `POST /api/v1/panel/services/{name}/start`
  - `POST /api/v1/panel/services/{name}/stop`
- Global settings management endpoints:
  - `GET /api/v1/panel/global-settings`
  - `PUT /api/v1/panel/global-settings`
- Auto-refresh overview every 5 seconds for operations visibility.

To harden production auth cookies, configure these keys in `Settings.json`:

- `WebSecureCookies` (`true`/`false`) - set to `true` behind HTTPS/reverse proxy.
- `WebCookieSameSite` (`Lax`, `Strict`, `None`) - defaults to `Lax`.

Example:

```json
{
  "WebSecureCookies": true,
  "WebCookieSameSite": "Lax"
}
```

## Container deployment

You can deploy using Docker:

```bash
docker compose up --build -d
```

Notes:
- The panel will be available on `http://<host>:9000/panel`.
- Ensure `Settings.json` exists on host and contains valid database credentials.
- For internet/public deployment, terminate TLS in reverse proxy and enable `WebSecureCookies=true`.


### Remote Linux deployment (SSH)

For automated remote deployment, use:

```bash
./scripts/deploy_remote.sh <host> <user> <password> [remote_dir]
```

Example:

```bash
./scripts/deploy_remote.sh 195.149.93.59 root 'your-password' /opt/ducksoup
```

This script will:
- install Docker on the remote server,
- clone/update DuckSoup repo,
- create `Settings.json` if missing,
- run `docker compose up -d --build`.

## Motivation

Since florian0 released [SRO_DevKit](https://gitlab.com/florian0/sro_devkit) as a client addition, Devsome
released [Silkroad Laravel](https://github.com/Devsome/silkroad-laravel) as a website for Silkroad so I thought it would
be time to release a public, open source filter.

## Special Thanks

- qqdev
    - for the kind words, the motivation and that you helped me on my questions
- [Devsome](https://github.com/Devsome/)
    - for the kind words, the motivation and ideas
    - his Silkroad Laravel project can be found [here](https://github.com/Devsome/silkroad-laravel)
- [florian0](https://gitlab.com/florian0/)
    - for the kind words, the motivation and ideas
    - his SRO_DevKit can be found [here](https://gitlab.com/florian0/sro_devkit)
- [pushedx](https://www.elitepvpers.com/forum/members/900141-pushedx.html)
    - for the original released SilkroadSecurityAPI (originaly
      released [here](https://www.elitepvpers.com/forum/sro-coding-corner/1063078-c-silkroadsecurity.html))
- [DaxterSoul](https://www.elitepvpers.com/forum/members/1084164-daxtersoul.html)
    - for the SilkroadDocs (can be found [here](https://github.com/DummkopfOfHachtenduden/SilkroadDoc/))
- Chernobyl
    - for the idea and the PacketHandler

## License

This code has been licensed under the *DON'T BE A DICK PUBLIC LICENSE*. For the full license text, see the
[LICENSE.txt](LICENSE.txt) file.
