import json
from pathlib import Path
import tempfile
import unittest
import zipfile

import package_free_windows as windows


class CandidateTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        self.programs = self.root / 'windows-x64'
        self.programs.mkdir()
        for name in windows.PROGRAMS:
            (self.programs / name).write_bytes(b'[]' if name.endswith('.json') else b'dummy')
        self.sources = {f'examples/{i}.json': b'{}' for i in range(8)}
        (self.root / 'pins.json').write_text(json.dumps(dict(source_revision='a' * 40, version='1.0.0', tag='runtime-v1.0.0')))
        (self.root / 'tool-info.json').write_text(json.dumps(dict(result=dict(
            product='FreeHearthstone', version='platform-v1.0.0', puzzles=8))))
        (self.root / 'catalog.tsv').write_bytes(b'index')
        self.reports = self.root / 'coverage'
        self.reports.mkdir()
        (self.reports / windows.REPORTS[0]).write_text(windows.sha(b'index'), encoding='utf-8')
        (self.reports / windows.REPORTS[1]).write_text('DBF\tID\n', encoding='utf-8')

    def members(self):
        return windows.members(self.root, '1.0.0', 'a' * 40, self.sources)

    def test_only_reviewed_members_are_packaged(self):
        (self.root / 'private.txt').write_bytes(b'not distributed')
        files = self.members()
        first, second = self.root / 'first.zip', self.root / 'second.zip'
        windows.write_zip(first, files)
        windows.write_zip(second, dict(reversed(list(files.items()))))
        self.assertEqual(first.read_bytes(), second.read_bytes())
        with zipfile.ZipFile(first) as z:
            self.assertEqual(set(z.namelist()), set(self.sources) | set(windows.PROGRAMS) |
                             {'coverage/' + name for name in windows.REPORTS})
        with self.assertRaises(FileExistsError):
            windows.write_zip(first, files)
        with self.assertRaises(ValueError):
            windows.write_zip(self.root / 'case.zip', {'x': b'', 'X': b''})

    def test_no_extra_program_or_local_settings(self):
        stray = self.programs / 'local.log'
        stray.write_bytes(b'never distribute')
        with self.assertRaises(ValueError):
            self.members()
        stray.unlink()
        (self.programs / windows.PROGRAMS[2]).write_text('[{"mode":"gateway","player":"unused"}]')
        with self.assertRaises(ValueError):
            self.members()

    def test_no_mixed_revision_or_stale_coverage(self):
        with self.assertRaises(ValueError):
            windows.members(self.root, '1.0.0', 'b' * 40, self.sources)
        with self.assertRaises(ValueError):
            windows.members(self.root, '1.0.1', 'a' * 40, self.sources)
        (self.root / 'catalog.tsv').write_bytes(b'another index')
        with self.assertRaises(ValueError):
            self.members()
        (self.root / 'catalog.tsv').write_bytes(b'index')
        (self.reports / windows.REPORTS[1]).write_text('DBF\tID\n1\tGAP\n')
        with self.assertRaises(ValueError):
            self.members()


if __name__ == '__main__':
    unittest.main()
