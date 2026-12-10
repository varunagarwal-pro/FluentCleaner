# 🌿 FluentCleaner Branching Strategy

![Project](https://img.shields.io/badge/Sentinel--Labs-Enterprise-0A66C2?style=flat-square)
![Tier](https://img.shields.io/badge/Fork-Tier%20C-blue?style=flat-square)
![Standard](https://img.shields.io/badge/Branch%20Standard-Mirror--Only-brightgreen?style=flat-square)

> [!IMPORTANT]
> This file defines how FluentCleaner branches relate to each other. It follows the central standard in `Docs/Upstream-Sync-Manual.md` (section 0), which wins on any conflict. If another document or agent suggests merging `main` into `custom`, merging upstream into any branch, or opening PRs on `main`, it is wrong.

## 🧭 Branches

| Branch | Role | Rules |
|---|---|---|
| `upstream-mirror` | **100% pure mirror** of `builtbybel/FluentCleaner` | Fast-forward only, owned by the sync engine. No edits, commits, PRs or merges ever. |
| `feat/*`, `fix/*`, `perf/*` | Your changes and the PRs to upstream | Based on `upstream-mirror` and rebased onto it whenever it moves. PR accepted → deleted. PR rejected → merged into `custom`, then deleted. |
| `custom` | **All of your customizations**, including the Startup manager | No PRs. Nothing to do with sync (the engine never reads it). Based on `upstream-mirror`, rebased when it moves. |
| `main` | Integration; build and publish from here | `upstream-mirror` + topic branches + `custom`, **merged**. Merge commits only: never a direct edit, commit or PR. |
| *anything else* | Stray | Not allowed; reported and removed by `cli.py prune`. |

```mermaid
flowchart TD
    upstream["builtbybel/FluentCleaner"] -->|"fast-forward only (engine)"| mirror["upstream-mirror (pure)"]
    mirror -->|base moves on every update| custom["custom (no PRs)"]
    mirror -->|base moves on every update| feat["feat/* , fix/* , perf/* (changes + upstream PRs)"]
    feat -->|"accepted: deleted"| mirror
    feat -->|"rejected: merge, delete"| custom
    mirror -->|merge| main["main (merges only)"]
    feat -->|merge| main
    custom -->|merge| main
    main -->|"build, test, publish to D:\\Program\\FluentCleaner"| prod["production"]
```

## 🔒 Rules

> [!WARNING]
> - **Never merge `main` into `custom` or into any topic branch.**
> - **Never merge upstream or `upstream-mirror` into `custom` or a topic branch.** Rebase them onto it, so `custom` stays "mirror plus our changes only".
> - **Never commit to, or open a PR on, `upstream-mirror` or `main`.** `main` only receives merge commits.
> - Resolve conflicts by hand, keeping the stronger of upstream and local behavior (see `UPSTREAM_DIVERGENCE_MAP.md`). Never use `-X ours` / `-X theirs`.

## 🔄 When `upstream-mirror` updates

The engine fast-forwards the mirror and opens one issue (`[upstream-sync] FluentCleaner: upstream moved...`). Then:

1. Triage the new upstream commits in `UPSTREAM_SYNC_LEDGER.md` (one row per commit, skill `upstream-sync`).
2. Topic branches: delete the ones whose upstream PR was accepted, rebase the rest onto the new `upstream-mirror` (merge rejected ones into `custom` first).
3. Rebase `custom` onto the new `upstream-mirror`. Resolve each conflict once, keeping local features and taking the upstream change.
4. Build and run `dotnet test FluentCleaner.Tests/FluentCleaner.Tests.csproj -c Release -p:Platform=x64`.
5. Merge `upstream-mirror`, the topic branches and `custom` into `main`, then publish (`dotnet publish -c Release -r win-x64 --self-contained true -p:Platform=x64`) and deploy to `D:\Program\FluentCleaner` from `main`.
6. Push rebased branches with `--force-with-lease` (ask first); never force-push `main` or `upstream-mirror`.

## 🧱 Why `feat/startup-manager` lives inside `custom`

The Startup page uses the Enterprise UI resources that exist only in `custom` (`DarkSlateCardStyle`, `Enterprise*Brush`, `HexToBrushConverter`, `MonoFont`, `ColumnHeaderStyle`, `SubtleCardStyle`, `ElectricAccentButtonStyle`, `DarkSecondaryButtonStyle`). On a bare `upstream-mirror` it builds but fails at runtime, so it ships as part of `custom`.
