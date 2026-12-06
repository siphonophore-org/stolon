# Branches

How work reaches `main`, leaves it as a release, and reaches the plugins.

## The One Branch

| Branch | Holds | Releases from it |
| :--- | :--- | :--- |
| `main` | Every change, and what is released. | Every release |

No other branch lives on the remote, and Stolon has no `unstable`. Commit every change straight to `main`. A plugin takes no commit until it is released, so `main` can hold work that is not yet released.

## Which Branch

* **Every change.** A component, a helper, a fix, a refactor, a raised dependency, and a guide all go to `main`.
* **A push.** Pushing to `main` is a [stop and ask](../starthere.md#stop-and-ask) item, since it can publish the docs site.

## What a Push Starts

| Workflow | Runs on a push to `main` | Runs on a pull request to `main` |
| :--- | :--- | :--- |
| `build.yaml` | When the push changes more than Markdown and `.gitignore` | The same |
| `layout.yaml` | When the push changes `src/css/`, `src/js/`, `src/templates/`, `docs/previews/`, `scripts/`, or the workflow | The same |
| `scan-codeql.yaml` | When the push changes more than Markdown. It also runs once a week | The same |
| `docs.yaml` | When the push changes a path [documentation.md](documentation.md#publishing-the-site) lists, and it publishes the site | Never |
| `release.yaml` | Never. It starts only from the Actions tab | Never |

## Dependencies

`.github/renovate.json` names no base branch, so Renovate opens its dependency pull requests against `main`.

## Release

A release is cut from `main` with the **Release** workflow, per [release.md](release.md). Its job runs only on `refs/heads/main`, so a run started from any other branch publishes nothing.

## How Plugins Pick It Up

A plugin takes a Stolon release when it raises the `Siphonophore.Stolon` version in its project file, per [release.md](release.md#how-plugins-pick-it-up).

* Zooid, Bract, and Necto each have `unstable` and `main`. Their Renovate opens a pull request against `unstable` for each Stolon release, on its own, as soon as it is out.
* Each of those plugins puts a raised Stolon version on `unstable`, where it ships in the plugin's next feature release. Its own branches.md gives the steps.
* To test unreleased work in a plugin, pack it with `scripts/pack.sh` and build the plugin against the local pack, per [testing.md](testing.md#consumer-build). Never commit a plugin against an unreleased pack.
