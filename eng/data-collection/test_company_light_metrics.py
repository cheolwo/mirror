import re
from types import SimpleNamespace
import unittest
from xml.etree import ElementTree
import zipfile

from company_light_metrics import (
    build_company_light, collect_report_sections, extract_period_metrics, normalize_sales,
)


CURRENT = "20261114000001"
PRIOR = "20251114000001"


def parse_amount(value):
    if value in (None, "", "-"):
        return None
    return int(str(value).replace(",", ""))


account_ids = {
    "revenue": "Revenue", "operating_profit": "OperatingProfitLoss", "net_income": "ProfitLoss",
    "operating_cash_flow": "CashFlowsFromUsedInOperatingActivities", "liabilities": "Liabilities", "equity": "Equity",
}
LEGACY = SimpleNamespace(
    METRIC_SHEETS={
        "revenue": {"IS", "CIS"}, "operating_profit": {"IS", "CIS"}, "net_income": {"IS", "CIS"},
        "operating_cash_flow": {"CF"}, "liabilities": {"BS"}, "equity": {"BS"},
    },
    METRIC_IDS={key: {"ifrs-full_" + name} for key, name in account_ids.items()},
    METRIC_NAMES={key: set() for key in account_ids}, NO_STANDARD_ID={"", "-"}, KRW_CURRENCIES={"KRW"},
    ifrs_ids=lambda value: {"ifrs-full_" + value}, _amount=parse_amount,
    _normalized_text=lambda value: re.sub(r"\s+", "", value or ""),
)


def item(name, sheet, *, year=2026, kind="11014", receipt=CURRENT, scope="CFS", **fields):
    return {"account_id": "ifrs-full_" + name, "account_nm": name, "currency": "KRW", "sj_div": sheet,
            "fs_div": scope, "corp_code": "99999999", "rcept_no": receipt, "reprt_code": kind,
            "bsns_year": str(year), **fields}


def light(values=None, evidence=None, **options):
    return build_company_light(**{
        "stock_code": "999999", "corp_code": "99999999", "name": "가상 기업", "sector": "일반",
        "source": {}, "values": values or {}, "evidence": evidence or {}, "disclosures": [],
        "report_sections": [], "as_of": "2026-11-28", **options,
    })


def reviews(content):
    return {"sections": {"going_concern": {"evidence": []}, "audit_opinion": {"evidence": []}}}


REPORT_PARSER = SimpleNamespace(
    extract_report=reviews, zipfile=zipfile,
    _read_xml_members=lambda content: [("auditor.xml", ElementTree.fromstring(content), False, None)],
    _text=lambda node: "".join(node.itertext()), _tag=lambda node: node.tag,
    _rows=lambda table: (([], [cell.text for cell in row], False) for row in table.findall("TR")),
)


class CompanyLightMetricsTests(unittest.TestCase):
    def test_quarter_compares_cumulative_income_and_matching_balance_dates(self):
        balances = [item("Liabilities", "BS", thstrm_amount="300", frmtrm_amount="7777")]
        current = [
            *balances,
            item("Revenue", "IS", thstrm_amount="300", frmtrm_amount="8888", frmtrm_q_amount="250",
                 thstrm_add_amount="1,100", frmtrm_add_amount="900"),
            item("CashFlowsFromUsedInOperatingActivities", "CF", thstrm_amount="120", frmtrm_amount="99",
                 frmtrm_q_amount="99", frmtrm_q_nm="제 3기 3분기말"),
        ]
        prior = [
            item("Liabilities", "BS", year=2025, receipt=PRIOR, thstrm_amount="260", frmtrm_amount="6666"),
            item("Revenue", "IS", year=2025, receipt=PRIOR, thstrm_add_amount="850", frmtrm_add_amount="700"),
        ]
        amounts, proof = extract_period_metrics(current, "11014", 2026, prior, legacy_metrics=LEGACY)
        self.assertEqual(amounts["revenue"], {"current": 1100, "prior": 900, "prior2": 700})
        self.assertEqual(amounts["liabilities"], {"current": 300, "prior": 260, "prior2": None})
        self.assertEqual(amounts["op_cash"], {"current": 120, "prior": 99, "prior2": None})
        self.assertEqual(proof["liabilities"]["prior"][0]["rcept_no"], PRIOR)
        self.assertEqual(proof["revenue"]["prior"][0]["field"], "frmtrm_add_amount")
        self.assertEqual(proof["op_cash"]["prior"][0]["field"], "frmtrm_q_amount")

    def test_ending_balance_and_wrong_scope_never_fill_a_quarter_gap(self):
        current = [item("Liabilities", "BS", thstrm_amount="300", frmtrm_amount="7777"),
                   item("Revenue", "IS", thstrm_amount="100", frmtrm_q_amount="88")]
        wrong_scope = [item("Liabilities", "BS", year=2025, scope="OFS", thstrm_amount="260")]
        values, _ = extract_period_metrics(current, "11014", 2026, wrong_scope, legacy_metrics=LEGACY)
        self.assertIsNone(values["liabilities"]["prior"])
        self.assertEqual(values["revenue"], dict.fromkeys(("current", "prior", "prior2")))

    def test_annual_and_quarter_one_use_distinct_source_columns(self):
        annual = [item("Revenue", "IS", year=2025, kind="11011", thstrm_amount="200",
                       frmtrm_amount="100", bfefrmtrm_amount="80")]
        one = [item("Revenue", "IS", kind="11013", thstrm_amount="50", frmtrm_amount="200", frmtrm_q_amount="40")]
        values, _ = extract_period_metrics(annual, "11011", 2025, legacy_metrics=LEGACY)
        self.assertEqual(values["revenue"], {"current": 200, "prior": 100, "prior2": 80})
        values, _ = extract_period_metrics(one, "11013", 2026, legacy_metrics=LEGACY)
        self.assertEqual(values["revenue"], {"current": 50, "prior": 40, "prior2": None})

    def test_cost_glow_shadow_and_darkness_require_proven_fields(self):
        rows = [item("Revenue", "IS", thstrm_add_amount="1,000"),
                item("OperatingProfitLoss", "IS", thstrm_add_amount="-40", frmtrm_add_amount="-20"),
                item("CashFlowsFromUsedInOperatingActivities", "CF", thstrm_amount="-300"),
                item("Liabilities", "BS", thstrm_amount="250"), item("Equity", "BS", thstrm_amount="100")]
        values, proof = extract_period_metrics(rows, "11014", 2026, legacy_metrics=LEGACY)
        row = light(values, proof)
        self.assertEqual(row["dark_level"], 2)
        self.assertEqual(row["dark_reasons"][0]["rcept_no"], CURRENT)
        self.assertEqual(len(row["dark_reasons"][0]["location"]), 2)
        self.assertEqual(row["glow"], 0.0)
        self.assertEqual(row["flow_in_cash"], 0.0)
        self.assertTrue(row["cash_leaving"])
        self.assertAlmostEqual(row["flow_out_cost"], 1.04)
        self.assertAlmostEqual(row["shadow"], 2.5 / 3)
        self.assertEqual(row["trend"]["op_income"], {"two_periods": "↓", "three_periods": None})
        proof["op_income"]["prior"] = []
        self.assertEqual(light(values, proof)["dark_level"], 1)
        self.assertEqual(light(values)["dark_level"], 0)
        self.assertEqual(light(values, proof, sector="금융업")["dark_level"], 0)
        self.assertIsNone(light(values, proof, sector="금융업")["glow"])

    def test_audit_current_year_with_risk_despite_clean_opinion(self):
        content = """<DOCUMENT><DOCUMENT-NAME>연결감사보고서</DOCUMENT-NAME><SECTION-1>
        <TITLE>독립된 감사인의 감사보고서</TITLE>
        <P>우리의 의견으로는 2026년 12월 31일의 연결재무제표를 공정하게 표시합니다.</P>
        <P>계속기업 관련 중요한 불확실성</P>
        <P>중요한 불확실성이 존재함을 나타냅니다.</P>
        <P>계속기업으로 존속 능력을 평가하는 책임이 있습니다.</P>
        </SECTION-1></DOCUMENT>"""
        current = collect_report_sections(content, 2026, REPORT_PARSER)
        outdated = collect_report_sections(content, 2025, REPORT_PARSER)
        source = {"rcept_no": CURRENT, "role": "latest_annual"}
        row = light(report_sections=[{**source, "sections": current}], sector="금융업")
        self.assertEqual(row["dark_level"], 3)
        self.assertEqual(row["dark_reasons"][0]["location"]["block_number"], 4)
        self.assertEqual(light(report_sections=[{**source, "sections": outdated}])["dark_level"], 0)

    def test_flags_retain_exact_recent_window_and_release_is_not_active_risk(self):
        entries = [
            {"rcept_dt": "20260929", "rcept_no": "20260929000001", "report_nm": "거래정지"},
            {"rcept_dt": "20260930", "rcept_no": "20260930000001", "report_nm": "유상증자"},
            {"rcept_dt": "20261128", "rcept_no": "20261128000001", "report_nm": "거래 정지 해제"},
            {"rcept_dt": "20261129", "rcept_no": "20261129000001", "report_nm": "회생"},
        ]
        row = light(disclosures=[*entries, entries[1]])
        self.assertEqual(row["dark_level"], 0)
        self.assertEqual([flag["color"] for flag in row["flags"]], ["red", "blue"])
        row = light(disclosures=[*entries, {"rcept_dt": "20261128", "rcept_no": "20261128000002",
                                           "report_nm": "관리종목 지정"}])
        self.assertEqual(row["dark_level"], 3)
        self.assertEqual(row["dark_reasons"][0]["rcept_no"], "20261128000002")

    def test_business_sites_keep_reported_precision_and_page_context(self):
        content = """<DOCUMENT><DOCUMENT-NAME>사업보고서</DOCUMENT-NAME><SECTION-1>
        <TITLE>II. 사업의 내용</TITLE><TABLE>
        <TR><TH>사업장</TH><TH>소재지</TH></TR>
        <TR><TD>조립 사업장</TD><TD>가상구 예시로 5</TD></TR>
        <TR><TD>다른 사업장</TD><TD>가상시</TD></TR>
        <TR><TD>집계 행</TD><TD>가상시 외</TD></TR>
        </TABLE></SECTION-1></DOCUMENT>"""
        result = collect_report_sections(content, 2026, REPORT_PARSER)
        source = {"rcept_no": CURRENT, "role": "latest_annual", "sections": result}
        sites = light(report_sections=[source])["sites"]["business_sites"]
        self.assertEqual([site["precision"] for site in sites], ["street_address", "reported_area"])
        self.assertEqual(sites[0]["rcept_no"], CURRENT)
        self.assertEqual(sites[0]["location"]["row"], 2)

    def test_business_share_table_matches_current_year_and_preserves_reported_percentage(self):
        content = """<DOCUMENT><DOCUMENT-NAME>사업보고서</DOCUMENT-NAME><SECTION-1>
        <TITLE>사업의 개요</TITLE><TABLE>
        <TR><TH>구분</TH><TH>2026년 매출비중</TH></TR>
        <TR><TD>조립 부문</TD><TD>96.3%</TD></TR>
        <TR><TD>다른 부문</TD><TD>3.7%</TD></TR>
        <TR><TD>합계</TD><TD>100%</TD></TR>
        </TABLE></SECTION-1></DOCUMENT>"""
        report = {"rcept_no": CURRENT, "role": "latest_annual"}
        current = {**report, "sections": collect_report_sections(content, 2026, REPORT_PARSER)}
        mismatched = {**report, "sections": collect_report_sections(content, 2025, REPORT_PARSER)}
        shares = light(report_sections=[current])["sites"]["segment_revenue_shares"]
        self.assertEqual([row["share_reported"] for row in shares], ["96.3%", "3.7%"])
        self.assertEqual(shares[0]["location"]["row"], 2)
        self.assertIsNone(light(report_sections=[mismatched])["sites"]["segment_revenue_shares"])

    def test_log_sales_have_no_fake_zero_and_single_value_uses_midpoint(self):
        f = lambda amount: light({"revenue": {"current": amount}})
        rows = normalize_sales([f(0), f(10), f(100), f(1000)])
        self.assertEqual([row["flow_out_sales"] for row in rows], [None, 0.0, 0.5, 1.0])
        self.assertIn("flow_out_sales", rows[0]["missing"])
        self.assertEqual(normalize_sales([f(10)])[0]["flow_out_sales"], 0.5)


if __name__ == "__main__":
    unittest.main()
