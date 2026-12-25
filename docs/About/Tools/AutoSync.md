# AutoSync

## 1. Where to find it

| Access | Location | Item |
| --- | --- | --- |
| Menu bar | RiryTools > General Tools > AutoSync > Sync / Configuration | |
| Menu bar | Git > Sync / Configuration | |
| Main Menu | General Tools > AutoSync | Sync, Configuration |

## 2. Brief description

Commits scene and prefab saves to the checked-out Git branch and pushes them to the chosen remote.

## 3. What the tool can be used for

- Keeping a running Git history of scene and prefab saves, so a broken scene or prefab can be recovered from an earlier save.
- Backing your scenes and prefabs up to a Git server as you work. Materials, scripts, textures and settings are not included.

## 4. How the tool behaves

- Off until turned on, per user and per project (**Tools > RiryTools > General Tools > AutoSync > Sync**).
- Without a repository, one is created in the project folder with the Unity `.gitignore` and `.gitattributes`, and Git LFS is enabled. The first time, this needs the internet.
- On each scene or prefab save, only the saved files and their `.meta` files are committed (other assets, moves, renames, deletions, `.gitignore` and `.gitattributes` are yours to commit), titled with the time of the save by default. Configuration's **Commit title** template can use `{time}`, `{files}` (the saved files' names) and `{branch}`.
- When a remote is set, commits are pushed to it. A push that failed is tried again with the next save that makes a commit, and saves made while a push runs are committed together after it. Git's credential manager handles sign-in.
- Before pushing, if the remote branch has new commits, the branch is fast-forwarded to them, or its commits are rebased onto them (other changed files are stashed and put back; staging can change, and a file the remote also changed can come back with conflict markers, its stash left behind). If the rebase conflicts, it is aborted, the commits are copied to a new branch `autosync-conflict-<time>`, which is checked out and pushed, and a dialog says to merge it by hand. The local branch keeps them too, so set it to the remote's commit before merging. Sync stays on.
- Choosing a branch in **Configuration** asks to save modified scenes, commits pending saves, checks the branch out, then reopens the open scenes from disk as that branch has them; changes not saved at the prompt are dropped, and a scene the branch doesn't have is left out.
- **Configuration** sets the branch, remote, `.gitignore` and `.gitattributes`, shows whether the server has Git LFS, and lists tracked files over 100 MiB so they can be ignored; a save that would push such a file over HTTP(S) holds the push and offers **Fix Now**.
- Without Git installed, it links to the download.

## 5. Flow chart

```mermaid
flowchart TD
    O[Sync turned on] --> C{Repository exists?}
    C -- No --> D[Create repository, .gitignore, .gitattributes, Git LFS]
    A[Scene or prefab saved] --> B{Sync on?}
    B -- No --> Z[Nothing]
    B -- Yes --> E[Stage saved files and their .meta files]
    E --> F[Commit titled from the template, the save time by default]
    F --> G{Remote set?}
    G -- No --> Z2[Done]
    G -- Yes --> H{File over 100 MiB over HTTP S?}
    H -- Yes --> I[Hold the push, offer Fix Now]
    H -- No --> R{Remote has new commits?}
    R -- No --> J[Push to the remote]
    R -- Yes --> S{Fast-forward or rebase works?}
    S -- Yes --> J
    S -- No --> T[Abort, copy commits to autosync-conflict branch, push it, tell the user]
```

## 6. References

- Git and Git LFS (command line), Unity's standard `.gitignore` and `.gitattributes`.
