import os
import re
import subprocess
import tempfile
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
WORKFLOWS = ROOT / ".github/workflows"
PREPARATION = "work/1.9-roadmap-realignment"


class PreparationQualityWorkflowTests(unittest.TestCase):
    def test_official_workflows_include_preparation_without_removing_existing_branches(self):
        for name in ("ci.yml", "codeql.yml", "pr-quality.yml", "sonarqube.yml"):
            with self.subTest(name=name):
                workflow = (WORKFLOWS / name).read_text()
                for event in ("push", "pull_request"):
                    block = re.search(rf"(?m)^  {event}:\n((?:    .*\n)+)", workflow)
                    self.assertIsNotNone(block)
                    self.assertIn(PREPARATION, block.group(1))
                    self.assertIn('"Dev"', block.group(1))
                    self.assertIn('"Stable"', block.group(1))
                    if event == "pull_request":
                        self.assertIn('"release/**"', block.group(1))

    def test_manual_and_first_push_quality_detection_work_in_a_shallow_checkout(self):
        workflow = (WORKFLOWS / "pr-quality.yml").read_text()
        body = workflow.split("      - name: Detect changed areas\n", 1)[1].split("  yaml-lint:", 1)[0]
        shell = "\n".join(line[10:] for line in body.split("        run: |\n", 1)[1].splitlines() if line.strip())
        fixtures = [".github/workflows/ci.yml", ".github/ISSUE_TEMPLATE/bug.yml",
                    "tests/scripts/test_example.py", "CHANGELOG.md",
                    "packaging/VaultSync.Store/manifest.xml"]
        with tempfile.TemporaryDirectory() as tmp:
            repo = Path(tmp) / "repo"
            repo.mkdir()
            subprocess.run(["git", "init", "-q", str(repo)], check=True)
            for name in fixtures:
                path = repo / name
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_text("fixture")
            subprocess.run(["git", "-C", str(repo), "add", "."], check=True)
            subprocess.run(["git", "-C", str(repo), "-c", "user.name=QA", "-c", "user.email=qa@example.invalid",
                            "commit", "-qm", "fixture"], check=True)
            shallow = Path(tmp) / "shallow"
            subprocess.run(["git", "clone", "-q", "--depth=1", repo.as_uri(), str(shallow)], check=True)
            sha = subprocess.check_output(["git", "-C", str(shallow), "rev-parse", "HEAD"], text=True).strip()
            for event in ("workflow_dispatch", "push"):
                with self.subTest(event=event):
                    output, summary = Path(tmp) / "output", Path(tmp) / "summary"
                    output.write_text("")
                    summary.write_text("")
                    script = shell.replace("${{ github.event_name }}", event).replace("${{ github.event.before }}", "0"*40).replace("${{ github.sha }}", sha)
                    script = script.replace("${{ github.event.pull_request.base.sha }}", "").replace("${{ github.event.pull_request.head.sha }}", "")
                    subprocess.run(["bash", "-ec", script], cwd=shallow, check=True, env={
                        **os.environ, "GITHUB_OUTPUT": str(output), "GITHUB_STEP_SUMMARY": str(summary)})
                    self.assertEqual(dict.fromkeys(("workflows_changed", "templates_changed", "scripts_changed", "release_changed", "store_changed"), "true"),
                                     dict(line.split("=") for line in output.read_text().splitlines()))

    def test_missing_sonar_configuration_is_not_a_success_in_official_repository(self):
        workflow = (WORKFLOWS / "sonarqube.yml").read_text()
        body = workflow.split("      - name: Check SonarQube configuration\n", 1)[1].split("      - name: Checkout", 1)[0]
        shell = "\n".join(line[10:] for line in body.split("        run: |\n", 1)[1].splitlines() if line.strip())
        with tempfile.TemporaryDirectory() as tmp:
            output = Path(tmp) / "output"
            for repo, repository_id, configured, expected in (
                ("ATAC-Helicopter/VaultSync", "1092825856", False, 1),
                ("ATAC-Helicopter/VaultSync", "1092825856", True, 0),
                ("FGLabs-dev/VaultSync", "1092825856", False, 1),
                ("example/VaultSync", "2000000000", False, 0),
                ("ATAC-Helicopter/VaultSync", "2000000000", False, 0),
            ):
                with self.subTest(repo=repo, configured=configured):
                    output.write_text("")
                    env = {**os.environ, "GITHUB_OUTPUT": str(output), "GITHUB_REPOSITORY": repo,
                           "GITHUB_REPOSITORY_ID": repository_id, "SONAR_TOKEN": "",
                           "SONAR_ORGANIZATION": "", "SONAR_PROJECT_KEY": ""}
                    if configured:
                        env.update(SONAR_TOKEN="test-only", SONAR_ORGANIZATION="test-only", SONAR_PROJECT_KEY="test-only")
                    result = subprocess.run(["bash", "-ec", shell],
                                            env=env, capture_output=True, text=True)
                    self.assertEqual(expected, result.returncode)
                    if expected:
                        self.assertEqual("", output.read_text())
                        self.assertIn("trusted upstream qualification required", result.stdout)
                    else:
                        self.assertEqual(f"configured={str(configured).lower()}\n", output.read_text())

    def test_sonar_waits_for_actual_gate_and_does_not_grant_fork_secrets(self):
        s = (WORKFLOWS / "sonarqube.yml").read_text()
        self.assertIn("/d:sonar.qualitygate.wait=true", s)
        self.assertIn("/d:sonar.qualitygate.timeout=300", s)
        self.assertIn("SonarQube configuration missing for official analysis; trusted upstream qualification required.", s)
        self.assertNotIn("pull_request_target", s)
        self.assertIn('sonar.scm.revision="${EXPECTED_SOURCE_SHA}"', s)
        self.assertIn("scripts/validate_sonar_coverage.py", s)


if __name__ == "__main__":
    unittest.main()
