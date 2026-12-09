#!/usr/bin/env python3
"""Reject empty OpenCover reports or missing visited product source points."""
import sys
import xml.etree.ElementTree as ET
from pathlib import Path


def validate(path):
    root = ET.parse(path).getroot()
    if root.tag != 'CoverageSession':
        raise ValueError('Expected OpenCover CoverageSession.')
    summary = root.find('Summary')
    if summary is None:
        raise ValueError('Missing coverage summary.')
    total = int(summary.get('numSequencePoints', '0'))
    visited = int(summary.get('visitedSequencePoints', '0'))
    if not 0 < visited <= total:
        raise ValueError('No valid visited sequence points.')
    for product in ('VaultSync.Core', 'VaultSync.RecoveryController'):
        count = 0
        for module in root.findall('./Modules/Module'):
            name = Path((module.findtext('ModulePath') or '').replace('\\', '/')).name
            if name.casefold() != (product + '.dll').casefold():
                continue
            sources = {f.get('uid') for f in module.findall('./Files/File')
                       if '/' + product + '/' in f.get('fullPath', '').replace('\\', '/')
                       and f.get('fullPath', '').lower().endswith('.cs')}
            for point in module.findall('.//SequencePoint'):
                if (point.get('fileid') in sources and int(point.get('vc', '0')) > 0
                        and int(point.get('sl', '0')) > 0):
                    count += 1
        if not count:
            raise ValueError(f'No visited authored {product} source points.')
        print(f'{product}: {count} visited authored source points.')
    print(f'OpenCover: {visited}/{total} visited sequence points.')


def main(argv=None):
    args = sys.argv[1:] if argv is None else argv
    if len(args) != 1:
        print('Usage: validate_opencover_coverage.py coverage.xml', file=sys.stderr)
        return 2
    try:
        validate(Path(args[0]))
    except (OSError, ET.ParseError, ValueError) as error:
        print(f'OpenCover refused: {error}', file=sys.stderr)
        return 1
    return 0


if __name__ == '__main__':
    sys.exit(main())
