# The keys of the updates

The game only installs what was signed with one of the keys in this folder. Here there is only the public half of each: the
private one is a secret of the repository on GitHub, and nowhere else.

There are none until the owner has run this once, which makes the first one and puts both halves in their place:

```sh
tools/UpdateForge/make-key.sh
```

## Another key

Run it again. The new one is added to this folder, its private half becomes `UPDATE_SIGNING_KEY_NEXT`, and the releases are
signed with both: the games out there believe the old one, and learn about the new one. When everybody has a version that knows
it, for example after some months, the old one can go:

1. Delete its file from this folder.
2. Give `UPDATE_SIGNING_KEY` the private half of the new one, from the copy that `--keep` has made, and delete
   `UPDATE_SIGNING_KEY_NEXT`.

Whoever still has a version from before that has to download the game once by hand.
