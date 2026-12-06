r"""The keyboard layouts the user chose, as HKL values, from ``HKCU\Control Panel\International\User Profile``.

Mirrors ``csharp/src/GibberishRewriter.App/Win/UserLayouts.cs``, through ``winreg`` rather than ``Microsoft.Win32``.

``GetKeyboardLayoutList`` returns every layout loaded in the session, and after a resume through the lock screen
that includes the sign-in screen's layouts from ``HKU\.DEFAULT\Keyboard Layout\Preload``. The user's own choices
are the input method tips under each language subkey of the User Profile key, which is what the "auto" layout
setting uses to tell the two apart.
"""

from __future__ import annotations

import re
import winreg
from collections.abc import Callable, Iterator
from typing import Any

PROFILE_KEY = r"Control Panel\International\User Profile"
LAYOUTS_KEY = r"SYSTEM\CurrentControlSet\Control\Keyboard Layouts"
LAYOUT_ID_VALUE = "Layout Id"

_TIP = re.compile(r"([0-9A-Fa-f]{4}):([0-9A-Fa-f]{8})")
"""``LANG:KLID``, as the value names of a language subkey spell a keyboard layout. ASCII hex digits only."""

_LAYOUT_ID = re.compile(r"[0-9A-Fa-f]{1,4}")

_IME_MASK = 0xF0000000
_IME_PREFIX = 0xE0000000
_BASE_LAYOUT_MASK = 0xFFFF0000


def to_hkl(tip: str, layout_id_of: Callable[[str], str | None]) -> int | None:
    """The HKL of an input method tip ``LANG:KLID``, or None for a name that isn't a tip or can't be resolved.

    ``layout_id_of`` gets a KLID as 8 upper-case hex digits and returns the ``Layout Id`` text Windows keeps for
    it, or None. It is called only for a variant layout such as 00010409; an IME and a base layout need no lookup.
    """
    match = _TIP.fullmatch(tip)
    if match is None:
        return None
    language = int(match[1], 16)
    klid = int(match[2], 16)
    if klid & _IME_MASK == _IME_PREFIX:
        return klid
    if klid & _BASE_LAYOUT_MASK == 0:
        return (klid << 16) | language
    layout_id = layout_id_of(f"{klid:08X}")
    if layout_id is None or _LAYOUT_ID.fullmatch(layout_id) is None:
        return None
    return ((0xF000 | (int(layout_id, 16) & 0x0FFF)) << 16) | language


def read() -> frozenset[int]:
    """The HKL of every tip under every language subkey. Read-only, and never raises.

    A missing key, denied access or a value of an unexpected type gives fewer HKLs, possibly none.
    """
    found: set[int] = set()
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, PROFILE_KEY, 0, winreg.KEY_READ) as profile:
            for language in _enumerate(winreg.EnumKey, profile):
                found.update(_hkls_of(language))
    except OSError:
        pass
    return frozenset(found)


def _hkls_of(language: str) -> Iterator[int]:
    try:
        with winreg.OpenKey(
            winreg.HKEY_CURRENT_USER, rf"{PROFILE_KEY}\{language}", 0, winreg.KEY_READ
        ) as subkey:
            for name, _value, _kind in _enumerate(winreg.EnumValue, subkey):
                hkl = to_hkl(name, _layout_id_of)
                if hkl is not None:
                    yield hkl
    except OSError:
        return


def _enumerate(enum: Callable[[winreg.HKEYType, int], Any], key: winreg.HKEYType) -> Iterator[Any]:
    """``EnumKey`` or ``EnumValue`` until Windows has no more items, which it reports as an OSError."""
    index = 0
    while True:
        try:
            item = enum(key, index)
        except OSError:
            return
        yield item
        index += 1


def _layout_id_of(klid: str) -> str | None:
    """The ``Layout Id`` of a keyboard layout in HKLM, or None when it has none or isn't text."""
    try:
        with winreg.OpenKey(
            winreg.HKEY_LOCAL_MACHINE, rf"{LAYOUTS_KEY}\{klid}", 0, winreg.KEY_READ
        ) as key:
            value, _kind = winreg.QueryValueEx(key, LAYOUT_ID_VALUE)
    except OSError:
        return None
    return value if isinstance(value, str) else None
