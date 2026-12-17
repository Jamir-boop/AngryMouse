# AngryMouse website

The public website is a dependency-free static site in `public-site/`.
It is published at <https://jamir-boop.github.io/AngryMouse/>.

```sh
npm test
```

The tests check all routes, assets, links, and the GitHub download URLs.

Each push to `master` that changes `website/` runs
`.github/workflows/pages.yml`. The workflow runs the tests and then deploys
`public-site/` to GitHub Pages. You can also start it manually.

The site is served under the `/AngryMouse/` path. Pages use relative URLs.
`404.html` is served for a missing path at any depth, so it uses absolute
URLs that start with `/AngryMouse/`.

Installers and `version.json` are published as GitHub release assets, not on
this site. Meta Pixel stays disabled: `data-meta-pixel-id` is empty.
