import json
import tempfile
import unittest
from datetime import date
from pathlib import Path

import company_disclosures as disclosures


CORP = "00001357"


class FixtureAPI:
    def __init__(self, root, responses):
        self.root = root
        self.responses = iter(responses)
        self.calls = []

    def fetch(self, endpoint, params, path, **kwargs):
        self.calls.append((endpoint, params))
        status, payload = next(self.responses)
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(json.dumps(payload), encoding="utf-8")
        return status, payload, path

    @staticmethod
    def write_json(path, payload):
        path.write_text(json.dumps(payload), encoding="utf-8")

    @staticmethod
    def read_json(path):
        return json.loads(path.read_text(encoding="utf-8"))


def filing(receipt="20261113000010", day="20261114", title="분기보고서 (2026.09)", note=""):
    return {"corp_code": CORP, "rcept_no": receipt, "rcept_dt": day, "title": title, "rm": note}


def list_page(items):
    return "000", {"total_count": len(items), "total_page": 1, "page_no": 1, "list": items}


class CompanyDisclosuresTests(unittest.TestCase):
    def test_period_comes_from_report_title_and_fiscal_close(self):
        self.assertEqual(disclosures.report_period(filing(), 12), (2026, 9, 2026, "11014"))
        other_year = filing(title="[기재정정]반기보고서 (2026.12)")
        self.assertEqual(disclosures.report_period(other_year, 6), (2026, 12, 2027, "11012"))
        self.assertIsNone(disclosures.report_period(filing(note="철"), 12))
        self.assertIsNone(disclosures.report_period(filing(title="사업보고서 제출기한연장 신고서"), 12))

    def test_use_official_date_without_deriving_it_from_receipt(self):
        original = filing()
        self.assertEqual(disclosures.normalized_notice(original, CORP)["rcept_dt"], "20261114")
        with self.assertRaises(ValueError):
            disclosures.normalized_notice(original, CORP, begin="20261115")

    def test_catch_up_and_second_run_leave_same_disclosures_without_requests(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            entry = filing()
            seed = {CORP: {entry["rcept_no"]: entry}}
            api = FixtureAPI(root, [list_page([entry])])
            first = disclosures.collect_notices(api, api, seed, date(2026, 11, 10), date(2026, 11, 16))
            self.assertEqual(len(first[CORP]), 1)
            self.assertEqual(api.calls[0][1]["last_reprt_at"], "N")
            self.assertEqual(api.calls[0][1]["bgn_de"], "20261110")
            self.assertEqual(api.calls[0][1]["end_de"], "20261116")
            same = FixtureAPI(root, [])
            self.assertEqual(disclosures.collect_notices(same, same, seed, date(2026, 11, 10), date(2026, 11, 16)), first)
            self.assertEqual(same.calls, [])
            later = FixtureAPI(root, [("013", {})])
            disclosures.collect_notices(later, later, seed, date(2026, 11, 10), date(2026, 11, 19))
            self.assertEqual(later.calls[0][1]["bgn_de"], "20261117")

    def test_finance_accepts_prior_body_only_for_attachment_change(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            original = filing()
            newest = filing("20261115000020", "20261115", "[첨부정정]분기보고서 (2026.09)")
            rows = {"list": [{"rcept_no": original["rcept_no"], "corp_code": CORP, "bsns_year": "2026",
                              "reprt_code": "11014", "fs_div": "CFS"}]}
            api = FixtureAPI(root, [("000", rows)])
            actual = disclosures.financial_for_period(api, CORP, (2026, 9, 2026, "11014"), [original, newest], date(2026, 11, 16))
            self.assertEqual(actual[2], original["rcept_no"])
            newest["title"] = "[기재정정]분기보고서 (2026.09)"
            api = FixtureAPI(root, [("000", rows)])
            self.assertIsNone(disclosures.financial_for_period(api, CORP, (2026, 9, 2026, "11014"), [original, newest], date(2026, 11, 16)))


if __name__ == "__main__":
    unittest.main()
