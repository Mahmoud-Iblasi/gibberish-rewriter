"""The ``layouts`` setting: "auto" or explicit HKL values, checked against the installed layouts. Pure.

"auto" takes the one Latin and the one Arabic layout among the installed layouts, preferring the ones the user
chose (``user_layouts``) over the ones Windows loaded for the sign-in screen. An explicit HKL is checked against
the installed layouts only.

Mirrors ``csharp/src/GibberishRewriter.App/Win/LayoutPairResolver.cs``.
"""

from __future__ import annotations

import unicodedata
from collections.abc import Callable, Sequence, Set as AbstractSet
from dataclasses import dataclass

from gibberish_rewriter.app import app_messages
from gibberish_rewriter.win import hkl
from gibberish_rewriter.win.hkl import LayoutPair


@dataclass(frozen=True)
class PairResolution:
    """Either a pair or the notification that explains why there is none."""

    pair: LayoutPair | None
    error: str | None


def resolve(
    latin_setting: str,
    arabic_setting: str,
    installed: Sequence[tuple[int, str]],
    user_layouts: AbstractSet[int] = frozenset(),
) -> PairResolution:
    """``installed`` is each installed layout with what its KeyA types plain.

    ``user_layouts`` is the HKL of each layout the user chose. For "auto", the installed layouts of the script that
    are in it win; when none is, every installed layout of the script is a candidate, so an empty or unrelated set
    behaves as if it weren't passed. An explicit HKL ignores it.
    """
    latin, latin_error = _pick(latin_setting, installed, _is_ascii_letter, user_layouts)
    if latin_error is not None:
        return PairResolution(None, latin_error)
    arabic, arabic_error = _pick(arabic_setting, installed, _is_arabic_letter, user_layouts)
    if arabic_error is not None:
        return PairResolution(None, arabic_error)
    if latin == arabic:
        return PairResolution(None, app_messages.LAYOUTS_SAME)
    return PairResolution(LayoutPair(latin, arabic), None)


def _pick(
    setting: str,
    installed: Sequence[tuple[int, str]],
    is_script_letter: Callable[[str], bool],
    user_layouts: AbstractSet[int],
) -> tuple[int, str | None]:
    if setting == "auto":
        matches = [layout for layout, key_a in installed if len(key_a) == 1 and is_script_letter(key_a)]
        own = [layout for layout in matches if layout in user_layouts]
        candidates = own if own else matches
        return (candidates[0], None) if len(candidates) == 1 else (0, app_messages.LAYOUTS_NOT_FOUND)
    # An eight-hex-digit setting that is not hex raises, exactly as C#'s uint.Parse does; ConfigParser has
    # already answered layout.invalid for that case.
    value = hkl.parse(setting)
    if any(layout == value for layout, _ in installed):
        return value, None
    return 0, app_messages.layout_not_installed(setting)


def _is_ascii_letter(c: str) -> bool:
    """C#'s ``char.IsAsciiLetter``."""
    return "A" <= c <= "Z" or "a" <= c <= "z"


def _is_arabic_letter(c: str) -> bool:
    """The same test as TextConverter: U+0600-U+06FF with a letter category."""
    return "\u0600" <= c <= "\u06ff" and unicodedata.category(c).startswith("L")
