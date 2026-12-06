"""Mirrors csharp/tests/GibberishRewriter.App.Tests/UserLayoutsTests.cs.

``to_hkl`` is pure, so its tests run everywhere. The one test that reads the real registry is skipped unless
GIBBERISH_INTEGRATION=1, as the other Windows tests here are; it only reads.
"""

from __future__ import annotations

import os

import pytest

from gibberish_rewriter.win import layout_reader, user_layouts

INTEGRATION = os.environ.get("GIBBERISH_INTEGRATION") == "1"

# The Layout Ids Windows holds under HKLM\SYSTEM\CurrentControlSet\Control\Keyboard Layouts on the PC the spec
# was verified on: 00010409 -> "0002", 00010401 -> "0028", 00020401 -> "0029"; base layouts have none.


def _no_lookup(klid: str) -> str | None:
    raise AssertionError(f"the lookup must not be called, but was asked for {klid}")


@pytest.mark.parametrize(
    ("tip", "expected"),
    [
        ("0409:00000409", 0x04090409),
        ("2C01:00000401", 0x04012C01),
        ("2c01:00000401", 0x04012C01),
        ("0809:00000409", 0x04090809),
        ("0809:00000809", 0x08090809),
    ],
)
def test_a_base_layout_puts_its_klid_in_the_high_word_and_the_language_in_the_low_word(tip, expected):
    assert user_layouts.to_hkl(tip, _no_lookup) == expected


def test_a_variant_takes_its_layout_id_from_the_lookup():
    asked: list[str] = []

    def lookup(klid: str) -> str | None:
        asked.append(klid)
        return "0002"

    assert user_layouts.to_hkl("0409:00010409", lookup) == 0xF0020409
    assert asked == ["00010409"]


def test_the_lookup_gets_the_klid_in_upper_case():
    asked: list[str] = []

    def lookup(klid: str) -> str | None:
        asked.append(klid)
        return "0002"

    user_layouts.to_hkl("0409:0001a409", lookup)
    assert asked == ["0001A409"]


@pytest.mark.parametrize(
    ("tip", "layout_id", "expected"),
    [
        ("0401:00010401", "0028", 0xF0280401),
        ("0401:00010401", "28", 0xF0280401),
        ("0401:00020401", "0029", 0xF0290401),
    ],
)
def test_a_layout_id_of_one_to_four_hex_digits_is_accepted(tip, layout_id, expected):
    assert user_layouts.to_hkl(tip, lambda klid: layout_id) == expected


@pytest.mark.parametrize("layout_id", [None, "zz", "12345", ""])
def test_a_variant_without_a_usable_layout_id_has_no_hkl(layout_id):
    assert user_layouts.to_hkl("0409:00010409", lambda klid: layout_id) is None


def test_an_ime_klid_is_the_hkl_and_needs_no_lookup():
    assert user_layouts.to_hkl("0411:E0010411", _no_lookup) == 0xE0010411


@pytest.mark.parametrize(
    "name",
    [
        "CachedLanguageName",
        "FeaturesToInstall",
        "0411:{03B5835F-F03C-411B-9CE2-AA23E1171E36}{A76C93D9-5523-4E90-AAFA-4DB112F9AC76}",
        "0409",
        "0409:0409",
        "04090:00000409",
        "",
        "0409:000004090",
        "0409-00000409",
    ],
)
def test_a_name_that_is_not_an_input_method_tip_has_no_hkl(name):
    assert user_layouts.to_hkl(name, _no_lookup) is None


@pytest.mark.parametrize("name", ["٠٤٠٩:00000409", "0409:٠٠٠٠٠٤٠٩", "0409:00000409\n"])
def test_only_ascii_hex_digits_make_a_tip(name):
    """Python's ``\\d`` and ``$`` would accept the Arabic-Indic digits and a trailing newline."""
    assert user_layouts.to_hkl(name, _no_lookup) is None


def test_read_gives_no_layouts_when_the_registry_cannot_be_opened(monkeypatch):
    """Missing key or denied access: the caller then behaves exactly as it did before the user's list existed."""

    def refuse(*args):
        raise PermissionError(5, "Access is denied")

    monkeypatch.setattr(user_layouts.winreg, "OpenKey", refuse)
    assert user_layouts.read() == frozenset()


@pytest.mark.skipif(not INTEGRATION, reason="Windows integration test. Set GIBBERISH_INTEGRATION=1 to run it.")
def test_the_users_layouts_share_one_with_the_installed_layouts():
    """The user's list is where the loaded layouts came from, so at least one HKL appears in both."""
    own = user_layouts.read()
    assert own & set(layout_reader.installed_layouts())
