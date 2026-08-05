# rattlepop website

The public website is a dependency-free static site in `public-site/`.

```powershell
.\deploy.ps1 -ValidateOnly
.\deploy.ps1
```

The first command validates all routes, assets, prices, links, and release
gates. The second repeats validation and deploys to the `rattlepop` Cloudflare
Pages project through the locally authenticated Wrangler CLI.

Do not add an installer, `version.json`, checkout URL, or Meta Pixel ID until
the corresponding release blocker in `../plan.md` is complete.
