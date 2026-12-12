"""Keep reviewed geography bound to the same R88 members and zoom levels."""
import csv
import hashlib
import json
from pathlib import Path
import unittest

from reviewed_map import checked_data


class ReviewedMapTests(unittest.TestCase):
    def setUp(self):
        self.layers = {"Regions": [("巴厘省", -8.3412, 115.179)]}
        self.members = [["Regions", 0, "巴厘省", -8.3412, 115.179]]
        self.data = {
            "entities": [["Regions", 0], ["local", "city", "巴厘", 12, 23]],
            "labels": [[0, 5, 0, 0, None, 13, 0], [1, 5, 1, -2, None, 12, 0]],
            "symbols": [[5, 12, 23, 0, 0, "circle", 9, 1, 1, None]],
            "joins": [], "source_sha256": {},
        }

    def test_bound_region_and_independent_town(self):
        self.assertIs(self.data, checked_data(self.data, self.members, self.layers))

    def test_changed_upstream_member_is_not_assigned_to_another_city(self):
        self.layers["Regions"][0] = ("另一地区", -8.3412, 115.179)
        with self.assertRaisesRegex(ValueError, "changed"):
            checked_data(self.data, self.members, self.layers)

    def test_one_owner_per_member_and_zoom(self):
        self.data["joins"] = [[1, 5, "Regions", 0]]
        with self.assertRaisesRegex(ValueError, "Two labels"):
            checked_data(self.data, self.members, self.layers)

    def test_marker_does_not_bind_a_different_zoom(self):
        self.data["symbols"][0][0] = 6
        with self.assertRaisesRegex(ValueError, "owner"):
            checked_data(self.data, self.members, self.layers)

    def test_boolean_cannot_be_rendered_as_an_offset(self):
        self.data["labels"][0][2] = True
        with self.assertRaisesRegex(ValueError, "placement"):
            checked_data(self.data, self.members, self.layers)


class SourceInkTests(unittest.TestCase):
    def test_each_reviewed_pixel_has_one_owner(self):
        root = Path(__file__).resolve().parents[1]
        evidence = json.loads((root / "dict/placenames/reviewed_map_evidence.json").read_bytes())
        originals = {tile: digest for tile, digest, _ in evidence["tiles"]}
        masks = {}
        for claim in evidence["source_fragment_claims"]:
            tile = claim["tile"]
            zoom, x, y = map(int, tile.split("/"))
            mask = masks.setdefault(tile, bytearray(256 * 256))
            owner = claim["source_owner"]
            resolved = claim["resolved_owner"]
            kind = resolved[0]
            if kind == "label":
                region, label = evidence["labels"][resolved[1]][:2]
                if "record_id" in owner:
                    self.assertEqual(label, "Map-" + owner["record_id"])
                    category = 3
                else:
                    self.assertEqual((evidence["regions"][region], label), (owner["region"], owner["label_id"]))
                    category = 1
            elif kind == "upstream":
                self.assertEqual(resolved[1:4], [owner["layer"], owner["index"], zoom])
                category = 2
            else:
                self.assertEqual(resolved[:2], ["source_only", owner["source_id"]])
                category = 4
            self.assertEqual(claim["status"], "source_only" if kind == "source_only" else "approved")
            count = 0
            for row, start, stop in claim["world_runs"]:
                self.assertEqual(row // 256, y)
                self.assertTrue(256 * x <= start < stop <= 256 * (x + 1))
                offset = (row % 256) * 256 + start % 256
                length = stop - start
                self.assertFalse(any(mask[offset:offset + length]), tile + " ink counted twice")
                mask[offset:offset + length] = bytes([category]) * length
                count += length
            self.assertEqual(count, claim["pixels"])

        # The queue pins the original PNG and the pre-review mask, independently of ownership.
        with (root / "docs/MAP_LABEL_REVIEW_QUEUE.csv").open(encoding="utf-8", newline="") as stream:
            rows = csv.reader(stream)
            next(rows)
            for tile, _, total, edge, native, added, pending, left, _, png, digest in rows:
                mask = masks.pop(tile)
                self.assertEqual(originals[tile], png)
                self.assertEqual([mask.count(i) for i in range(1, 5)], list(map(int, (edge, native, added, pending))))
                self.assertEqual(len(mask) - mask.count(0), int(total) - int(left))
                binary = bytes(int(value > 0) for value in mask)
                self.assertEqual(hashlib.sha256(binary).hexdigest(), digest)
        self.assertFalse(masks)


if __name__ == "__main__":
    unittest.main()
