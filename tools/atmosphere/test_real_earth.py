# SPDX-License-Identifier: GPL-3.0-or-later
"""Synthetic format and conversion checks without installed data."""
import base64
import unittest
import xml.etree.ElementTree as ET
import zlib

import numpy as np

from .readers.real_earth import _amplitude, _decode, _seasonal, _short_hash


class TestRealEarth(unittest.TestCase):
    def test_raw_deflate_little_endian_and_lengths(self):
        node = ET.Element("climate")
        field = ET.SubElement(node, "testDeflate")
        raw = bytes.fromhex("dc 05 ff ff")
        encoder = zlib.compressobj(wbits=-15)
        data = encoder.compress(raw) + encoder.flush()
        field.text = base64.b64encode(data).decode()
        values = _decode(node, "test", "<u2", 2)
        np.testing.assert_equal(_amplitude(values), [15., np.nan])
        with self.assertRaises(ValueError):
            _decode(node, "test", "<u2", 3)
        field.text = base64.b64encode(data[:-1]).decode()
        with self.assertRaises(ValueError):
            _decode(node, "test", "<u2", 2)

    def test_local_seasons_and_missing_amplitudes(self):
        mean = np.array([10., 10., 25., -2.])
        raw = np.array([7., 7., np.nan, np.nan])
        winter, summer = _seasonal(mean, raw, np.array([45., -45., 0., -90.]))
        np.testing.assert_equal(winter, [3., 3., 22., -30.])
        np.testing.assert_equal(summer, [17., 17., 28., 26.])

    def test_core_biome_hashes(self):
        self.assertEqual(_short_hash("Ocean"), 27374)
        self.assertEqual(_short_hash("Lake"), 9134)
        self.assertEqual(_short_hash("SeaIce"), 24257)
        self.assertEqual(_short_hash("IceSheet"), 43595)
