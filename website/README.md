# AngryMouse website

The public website is a dependency-free static site in `public-site/`.

```powershell
.\deploy.ps1 -ValidateOnly
.\deploy.ps1
```

The first command validates all routes, assets, links, and the GitHub
download URLs. The second repeats validation and deploys to the `angrymouse` Cloudflare
Pages project through the locally authenticated Wrangler CLI.

Installers and `version.json` are published as GitHub release assets, not on
this site. Meta Pixel stays disabled: `data-meta-pixel-id` is empty.
