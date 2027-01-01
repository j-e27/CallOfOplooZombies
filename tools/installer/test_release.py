"""Offline release checks. No credentials or real release files required."""
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import release


class ReleaseTests(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        build = patch.object(release, "BUILD", Path(folder.name))
        build.start()
        self.addCleanup(build.stop)
        self.manifest, self.setup = release.files("0.2.0")
        self.setup.parent.mkdir(parents=True)
        self.setup.write_bytes(b"setup")
        self.manifest.write_text(f"0.2.0|5|{release.digest(self.setup)}|test")
        self.hashes = release.fingerprints("0.2.0")

    def test_bad_installer(self):
        self.setup.write_bytes(b"other")
        with self.assertRaises(RuntimeError):
            release.fingerprints("0.2.0")

    def test_invalid_version(self):
        for version in ["0.2", "../0.2.0", "0.02.0", "v0.2.0"]:
            with self.assertRaises(RuntimeError):
                release.version_tuple(version)

    def test_signing_settings(self):
        stamp = "http://time.example"
        for thumbprint, timestamp, expected in [
                ("", "", []), ("ab " * 20, stamp, ["-PublisherThumbprint", "ab" * 20, "-TimestampUrl", stamp]),
                ("ab" * 20, "", None), ("", stamp, None), ("xy" * 20, stamp, None)]:
            settings = dict(OPLOO_SIGN_THUMBPRINT=thumbprint, OPLOO_SIGN_TIMESTAMP=timestamp)
            with patch.dict(release.os.environ, settings):
                if expected is None:
                    with self.assertRaises(RuntimeError):
                        release.signing()
                else:
                    self.assertEqual(release.signing(), expected)

    def simulate(self, corrupt=False):
        draft = dict(id=1, tag_name="v0.2.0", body="notes", target_commitish="abc", draft=True, assets=[])
        published = []

        def fake(session, method, path, **kwargs):
            if path.startswith("/releases?"):
                return [draft]
            if method == "POST":
                name = kwargs["params"]["name"]
                asset = dict(state="uploaded", name=name, size=len(kwargs["data"].read()),
                             digest="sha256:" + self.hashes[name])
                if name == self.setup.name and corrupt:
                    asset["digest"] = "wrong"
                draft["assets"].append(asset)
                return asset
            if method == "PATCH":
                published.append(kwargs["json"])
                return {"html_url": "test"}
            return draft

        with patch.object(release, "api", fake), patch.object(release, "latest", return_value="0.1.28"), \
                patch.object(release, "git", return_value=""):
            def upload():
                release.publish_draft(None, "0.2.0", "0.1.28", "abc", "notes", self.hashes)
            if corrupt:
                with self.assertRaises(RuntimeError):
                    upload()
                self.assertFalse(published)
            else:
                upload()
                self.assertEqual(len(draft["assets"]), 2)
                self.assertEqual(published, [dict(draft=False, prerelease=False, make_latest="true")])

    def test_publish(self):
        self.simulate()

    def test_bad_upload_blocks_publish(self):
        self.simulate(corrupt=True)


if __name__ == "__main__":
    unittest.main()
