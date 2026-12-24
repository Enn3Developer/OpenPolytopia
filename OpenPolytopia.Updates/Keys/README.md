# The keys of the updates

The game only installs what was signed with one of the keys in this folder. Here there is only the public half of each: the
private one is a secret of the repository on GitHub, and nowhere else.

There are none until the owner has run this once, which makes the first one and puts both halves in their place:

```sh
tools/UpdateForge/make-key.sh
```

To change the key, run it again: the new one is added next to the old one. The next release still has to be signed with the
old secret, so that the games out there accept it and learn about the new key; the ones after it use the new secret.
