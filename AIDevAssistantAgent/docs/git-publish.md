# Publishing a project to Git

DevAssistant can push **any folder on this machine** to a Git repository
you have already created. It is not tied to this project: point it at a
path, give it a remote URL, and it initialises, commits and pushes.

## 1. Create the credentials file

Credentials are read from a plain text file on your machine. They are
never stored in the database, never written into any repository, and
never sent anywhere except to the `git` process itself.

Default location:

```
%USERPROFILE%\.devassistant\git-credentials.txt
```

Format, one section per Git host:

```ini
# Lines starting with # or ; are comments.

[github.com]
username = your-github-username
token    = your-personal-access-token

[gitlab.com]
username = your-gitlab-username
token    = your-gitlab-token
```

Notes:

- The `token` is a **personal access token**, not your account password.
  GitHub no longer accepts passwords over HTTPS. The token needs the
  `repo` scope to push.
- `user`, `login`, `password` and `pat` are accepted as alternative key
  names.
- A file with no `[section]` header is used for any host.
- A section may be written as a full URL, for example
  `[https://github.com/owner/repo.git]`; only the host is used.
- **Keep this file outside any folder you publish.** The app warns you
  if it finds the file inside the folder being pushed.

To use a different location, set it in `appsettings.json`:

```json
"Git": {
  "CredentialsFilePath": "D:\secure\my-git-credentials.txt"
}
```

Environment variables such as `%USERPROFILE%` are expanded.

## 2. Create the remote repository

Create an **empty** repository on your Git host first: no README, no
`.gitignore`, no licence. DevAssistant does not create remote
repositories, so that it works with any host and needs only push access.

If the remote already has commits, the push is rejected. Either pull and
merge them yourself, or tick **Force push** to overwrite the remote.

## 3. Publish

Open **Publish to Git** in the navigation menu, then:

1. Enter the local folder and press **Check folder**. This changes
   nothing; it reports whether the folder is already a repository, which
   branch it is on, and which files would be included.
2. Enter the remote URL, branch and commit message.
3. Press **Publish to Git**.

A `.gitignore` in the folder is respected, so build output such as `bin`
and `obj` stays out of the commit. If the folder has no `.gitignore`,
the preview warns you before anything is committed.

## What the agent does

| Step | Command |
| --- | --- |
| Initialise, if needed | `git init -b <branch>` |
| Select the branch | `git checkout` / `git symbolic-ref` |
| Stage | `git add --all` |
| Commit, if anything is staged | `git commit -m "<message>"` |
| Point at the remote | `git remote add` / `set-url origin` |
| Push | `git push --set-upstream origin <branch>` |

## HTTP API

The same capability is available without the UI:

| Method | Route | Purpose |
| --- | --- | --- |
| `GET` | `/api/git/credentials` | Which hosts are configured. Returns no tokens. |
| `GET` | `/api/git/inspect?path=<folder>` | Preview, changes nothing. |
| `POST` | `/api/git/publish` | Publish and wait for the result. |
| `POST` | `/api/git/publish/queue` | Publish as a background task. |
| `GET` | `/api/git/history` | Previous publishes. |

Request body for both publish routes:

```json
{
  "localPath": "C:/path/to/project",
  "remoteUrl": "https://github.com/owner/repository.git",
  "branch": "main",
  "commitMessage": "Initial commit",
  "authorName": "Your Name",
  "authorEmail": "you@example.com",
  "forcePush": false
}
```

Credentials are deliberately **not** accepted in the request body. The
server reads them from the local file.

## How credentials reach git

The token is written to a single-use file in the system temp folder, in
the format git's `store` helper expects, and handed to git with
`-c credential.helper=store --file=...`. The file is deleted as soon as
the push finishes, including when it fails.

This means the token is never:

- placed on a command line, where other processes could read it;
- written into `.git/config` as part of the remote URL;
- saved to the DevAssistant database;
- written to a log. Command output is passed through a redactor that
  replaces token values and strips `user:password@` from any URL.

## Troubleshooting

| Message | Cause |
| --- | --- |
| *No credentials were found for 'host'* | No matching section in the credentials file. |
| *The remote rejected the credentials* | Wrong or expired token, or it lacks push access. |
| *The remote repository was not found* | Repository does not exist, or the URL is wrong. |
| *The remote has commits this branch does not* | Pull and merge, or use force push. |
| *Git is not available* | Install Git and make sure it is on `PATH`. |
