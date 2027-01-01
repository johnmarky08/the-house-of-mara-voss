# Put the Website Online

This folder is the website for The House of Mara Voss. These steps put it on
Cloudflare Pages at **https://the-house-of-mara-voss.pages.dev**. It is free and
takes about ten minutes. After that, every push to `main` updates the site by
itself.

The button names were checked against Cloudflare's and GitHub's help pages in
January 2027. They move things around sometimes, so look for the closest match.

## Before You Start

You need:

- the repository on GitHub, with the `website` folder **and** `Player Guide.pdf` pushed to `main`
- a free Cloudflare account: [dash.cloudflare.com/sign-up](https://dash.cloudflare.com/sign-up)

To see the site on your own computer first, install
[Node.js](https://nodejs.org) 22.17 or newer, then:

```sh
cd website
npm install
npm run dev
```

Open the address it prints. `npm run build` followed by `npm run preview` shows
the finished version.

## 1. Connect the Repository

1. Sign in to [dash.cloudflare.com](https://dash.cloudflare.com).
2. Open **Workers & Pages**, and press **Create application**.
3. At the bottom of the page, next to Pages, press **Get started** or
   **Continue to Pages**.

   > Cloudflare suggests Workers first. Choose **Pages**: only Pages gives you a
   > `.pages.dev` address.

4. Choose **Import an existing Git repository**, then **GitHub**, and sign in.
5. When GitHub asks, choose **Only select repositories** and pick
   `the-house-of-mara-voss`.
6. Select the repository and press **Begin setup**.

## 2. Fill In the Build Settings

| Field | Write |
|---|---|
| Project name | `the-house-of-mara-voss` |
| Production branch | `main` |
| Framework preset | `None` |
| Build command | `npm run build` |
| Build output directory | `build` |
| Root directory (advanced) → Path | `website` |

The project name becomes the address, so type it exactly. If the address you are
given has extra letters at the end, somebody already has that name.

Under **Environment variables**, add one:

| Variable name | Value |
|---|---|
| `NODE_VERSION` | `22` |

Press **Save and Deploy**. The first build takes a minute or two. When it is
done, open the address.

## 3. Check It

- All seven pages open from the menu.
- **Guide → Read It Online** opens the PDF.
- An address that doesn't exist, such as `/attic`, shows "This Room Isn't Here".
- Paste the address into a chat with a friend. A picture of the house should
  appear. Each page has its own.

## 4. Put the Game on GitHub Releases

1. Export the Windows version from Godot. The steps are in the
   [main README](../README.md#make-a-windows-version).
2. Zip the `.exe` **together with** the `data_…` folder beside it and
   [THIRD-PARTY-NOTICES.txt](../THIRD-PARTY-NOTICES.txt).
   Name the zip something simple, like `TheHouseOfMaraVoss-Windows.zip`. It must
   be under 2 GB.
3. On the repository's GitHub page, press **Releases**, then
   **Draft a new release**.
4. Under **Choose a tag**, type `v1.0` and press **Create new tag**.
5. Write a title, and drag the zip into the box for binaries. Wait for the
   upload to finish.
6. Press **Publish release**.
7. Right-click the zip on the release page and copy its link. It looks like
   `https://github.com/johnmarky08/the-house-of-mara-voss/releases/download/v1.0/TheHouseOfMaraVoss-Windows.zip`

## 5. Add the Trailer and the Download

Both are in [src/lib/site.js](src/lib/site.js):

```js
export const YOUTUBE_ID = 'AbCdEf12345';
export const DOWNLOAD_URL = 'https://github.com/…/TheHouseOfMaraVoss-Windows.zip';
export const DOWNLOAD_SIZE = '120 MB';
export const GAME_VERSION = '1.0';
```

- `YOUTUBE_ID` is only the code at the end of the video's link. For
  `https://youtu.be/AbCdEf12345` it is `AbCdEf12345`. The video must be Public or
  Unlisted, and **Allow embedding** must be on.
- While they are empty, the site says "Coming Soon".

Commit and push. The site updates itself in a minute or two.

## Good to Know

**Only build when the site changes.** In your Pages project, go to **Settings →
Build → Build watch paths**. Set **Include paths** to `website/*` and
`Player Guide.pdf`. Work on the game then won't use up any of your 500 free
builds a month.

**Something broke after a push.** Open the project's **Deployments**, find the
last one that worked, and choose **Rollback to this deployment** from its menu.

**Every other branch gets its own preview address**, so you can try a change
before it goes to `main`.

**A new address.** If you ever move to your own domain, add it under **Custom
domains**, then change `SITE_URL` in `src/lib/site.js` and the address in
`static/robots.txt`. Thumbnails and search engines use them.

## If the Build Fails

| The log says | Do this |
|---|---|
| `Could not read package.json` | **Root directory** is not `website` |
| `Output directory "build" not found` | **Build output directory** is not `build` |
| `Unsupported engine`, or a syntax error inside `node_modules` | `NODE_VERSION` is missing or too old |
| `Player Guide.pdf` not found | The PDF is not pushed, or it was renamed |

After changing a setting, open **Deployments** and choose **Retry deployment**.

## Where Things Are

| Path | What is in it |
|---|---|
| `src/lib/site.js` | Links, version, names: everything that may change |
| `src/routes` | One folder for each page |
| `src/lib/novel` | The story, as plain text |
| `src/lib/parts` | The pieces pages share: menu, footer, talking box, weather |
| `src/lib/art`, `src/lib/sound` | Pictures and sounds |
| `static/og` | The thumbnail for each page |
| `static/_headers` | Security rules Cloudflare sends with every page |
