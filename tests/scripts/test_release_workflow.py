import unittest
import itertools
import json
import re
import os
import subprocess
import tempfile
import textwrap
from pathlib import Path


class ReleaseWorkflowTests(unittest.TestCase):
    def test_updater_matrix_qualifies_every_enabled_platform(self):
        workflow = (Path(__file__).resolve().parents[2] / ".github/workflows/release-assets.yml").read_text()
        match = re.search(r'updater_matrix="\$\(jq .*?\n\s+\]\}.*?\n', workflow, re.S)
        self.assertIsNotNone(match)
        runners = {
            "windows": ["windows-latest"],
            "macos": ["macos-latest", "macos-15-intel"],
            "linux": ["ubuntu-latest", "ubuntu-24.04-arm"],
        }
        for target, flags in itertools.product(("1.9.0-beta.1", "1.9.0-beta.2", "1.9.0-beta.3", "1.9.0"),
                                                itertools.product((False, True), repeat=len(runners))):
            with self.subTest(target=target, flags=flags):
                stable = target == "1.9.0"
                macos_dmg = (stable or target in ("1.9.0-beta.2", "1.9.0-beta.3")) and not flags[1]
                result = subprocess.run(
                    ["bash", "-e", "-c", match.group(0) + '\nprintf "%s" "$updater_matrix"'],
                    env={**os.environ, "target": target, **{f"INCLUDE_{name.upper()}_PATCHES": json.dumps(enabled)
                                         for name, enabled in zip(runners, flags)}},
                    capture_output=True, text=True, check=True,
                )
                expected = [{"os": runner, "artifact": f"{name}-release-assets", "patch": enabled,
                             **({"dmg": True} if name == "macos" and macos_dmg else {})}
                            for (name, options), enabled in zip(runners.items(), flags)
                            if stable or enabled or (name == "macos" and macos_dmg)
                            for runner in options]
                self.assertEqual({"include": expected}, json.loads(result.stdout))
        job = workflow.split("  updater-qualification:\n", 1)[1].split("  release-manifest:\n", 1)[0]
        self.assertIn("inputs.include_windows_patches || inputs.include_macos_patches || inputs.include_linux_patches", job)
        self.assertIn("inputs.target_version == '1.9.0-beta.3'", job)
        self.assertIn("name: ${{ matrix.artifact }}", job)
        self.assertIn("name: canonical-release-manifest", job)
        self.assertIn("--installer-only", job)
        self.assertIn('--source-commit "$GITHUB_SHA"', job)

    def test_beta3_retains_linux_and_windows_recovery_gate(self):
        workflow = (Path(__file__).resolve().parents[2] / ".github/workflows/release-assets.yml").read_text()
        match = re.search(r'if \[\[ "\$target" == 1\.9\.0-beta\.2.*?\n\s+fi', workflow, re.S)
        self.assertIsNotNone(match)
        result = subprocess.run(
            ["bash", "-ec", "python3() { printf '%s\\n' \"$*\"; };\n" + match.group(0)],
            env={**os.environ, "target": "1.9.0-beta.3"}, capture_output=True, text=True, check=True,
        )
        self.assertEqual(
            "scripts/disk_support.py check --require-source-os linux --require-source-os windows",
            result.stdout.strip(),
        )

    def test_stable_190_draft_requires_all_five_exact_installer_rollback_receipts(self):
        workflow = (Path(__file__).resolve().parents[2] / ".github/workflows/release-assets.yml").read_text()
        step = workflow.split("      - name: Verify installer qualification against the signed asset inventory\n")[1]
        check = textwrap.dedent(step.split("        run: |\n", 1)[1].split("\n      - name:", 1)[0])
        assets = {
            "windows-latest": "VaultSync-Setup-1.9.0.exe",
            "macos-latest": "VaultSync-1.9.0-macos-apple-silicon.dmg",
            "macos-15-intel": "VaultSync-1.9.0-macos-intel.dmg",
            "ubuntu-latest": "VaultSync-1.9.0-linux-x64.deb",
            "ubuntu-24.04-arm": "VaultSync-1.9.0-linux-arm64.deb",
        }
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            sha, digest = "a" * 40, "b" * 64
            (root / "source-run.json").write_text(json.dumps({"head_sha": sha}))
            (root / "release-assets").mkdir()
            (root / "release-assets/vaultsync-release-manifest.json").write_text(json.dumps(
                {"assets": [{"name": asset, "sha256": digest} for asset in assets.values()]}))
            for runner, asset in assets.items():
                receipt = root / f"updater-receipts/updater-qualification-{runner}/installer/updater-qualification.json"
                receipt.parent.mkdir(parents=True)
                receipt.write_text(json.dumps({"assetName": asset, "sourceCommit": sha, "archiveSha256": digest,
                                               "target": "1.9.0", "previous": "1.8.11", "rollbackVerified": True}))
            command = ["bash", "-e", "-o", "pipefail", "-c", check]
            env = {**os.environ, "TARGET_VERSION": "1.9.0", "PREVIOUS_VERSION": "1.8.11"}
            subprocess.run(command, cwd=root, env=env, check=True, capture_output=True)
            original = receipt.read_text()
            for values in ({"rollbackVerified": False}, {"sourceCommit": "c" * 40},
                           {"archiveSha256": "d" * 64}, {"previous": "1.8.9"}):
                with self.subTest(values=values):
                    receipt.write_text(json.dumps(json.loads(original) | values))
                    self.assertNotEqual(0, subprocess.run(command, cwd=root, env=env, capture_output=True).returncode)
            receipt.unlink()
            self.assertNotEqual(0, subprocess.run(command, cwd=root, env=env, capture_output=True).returncode)

    def test_final_drafts_require_authorized_source_and_preserve_stable_provenance(self):
        workflow = (Path(__file__).resolve().parents[2] /
                    ".github/workflows/release-assets.yml").read_text()
        self.assertIn('"$branch" != "Stable"', workflow)
        self.assertIn('"$release_candidate" == "true"', workflow)
        self.assertIn('scripts/release_draft.py source', workflow)
        self.assertIn('[[ "$(git rev-parse HEAD)" == "$source_sha" ]]', workflow)
        self.assertIn('--source-ref "$SOURCE_REF"', workflow)
        self.assertIn('git merge-base --is-ancestor "$source_sha" origin/Stable', workflow)

    def test_store_is_part_of_manifest_and_supply_chain_inputs(self):
        workflow = (Path(__file__).resolve().parents[2] /
                    ".github/workflows/release-assets.yml").read_text()
        manifest = workflow.split("  release-manifest:\n", 1)[1].split("  supply-chain-proof:\n", 1)[0]
        proof = workflow.split("  supply-chain-proof:\n", 1)[1]
        self.assertIn("name: windows-store-upload", manifest)
        self.assertIn("optional_args+=( --include-store-upload )", manifest)
        self.assertIn("name: windows-store-upload", proof)
        self.assertIn("Attest Microsoft Store upload SBOM", proof)
        self.assertIn("dist/store/VaultSync-Store-*-x64.msixupload", workflow)
        self.assertNotIn("dist/store/*.msixupload", workflow)

    def test_store_build_embeds_its_own_distribution_identity(self):
        workflow = (Path(__file__).resolve().parents[2] /
                    ".github/workflows/release-assets.yml").read_text()
        store = workflow.split("      - name: Build Microsoft Store upload package\n", 1)[1]
        store = store.split("      - name: Upload Windows artifacts\n", 1)[0]
        for property_value in ("VaultSyncPackageKind=microsoft-store-msix",
                               "VaultSyncUpdateSource=microsoft-store",
                               "VaultSyncOfficialBuild=true", "SourceRevisionId=${{ github.sha }}"):
            self.assertIn(property_value, store)


    def test_release_packages_use_only_the_validated_build_channel(self):
        workflow = (Path(__file__).resolve().parents[2] /
                    ".github/workflows/release-assets.yml").read_text()
        values = re.findall(r"[/\-]p:VaultSyncReleaseChannel=([^\n`]+)", workflow)
        self.assertEqual(7, len(values))
        self.assertTrue(all(v.strip() == "${{ needs.validate.outputs.build_channel }}" for v in values))
        self.assertIn("build_channel: ${{ steps.validate_inputs.outputs.build_channel }}", workflow)

    def test_channel_selection_executes_actual_workflow_policy(self):
        workflow = (Path(__file__).resolve().parents[2] /
                    ".github/workflows/release-assets.yml").read_text()
        match = re.search(r'case "\$channel:\$release_candidate" in.*?esac', workflow, re.S)
        self.assertIsNotNone(match)
        for channel, candidate, expected in [("beta", "false", "beta"),
                                             ("stable", "false", "stable"),
                                             ("stable", "true", "candidate"),
                                             ("beta", "true", None),
                                             ("unknown", "false", None),
                                             ("stable", "unknown", None)]:
            with self.subTest(channel=channel, candidate=candidate):
                result = subprocess.run(["bash", "-c", match.group(0) + '\nprintf "%s" "$build_channel"'],
                    env={**os.environ, "channel": channel, "release_candidate": candidate},
                    capture_output=True, text=True)
                if expected is None:
                    self.assertNotEqual(0, result.returncode)
                else:
                    self.assertEqual(0, result.returncode)
                    self.assertEqual(expected, result.stdout)
