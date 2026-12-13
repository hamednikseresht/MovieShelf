import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent / 'app'))

from movieshelf import ai  # noqa: E402


class PersianTitle(unittest.TestCase):
    def test_ai_translation_used_when_there_is_no_other(self):
        self.assertEqual(ai.persian_title({'fa_t': None, 'trt': {'Persian': 'چرخ و فلک'}}), 'چرخ و فلک')

    def test_own_title_wins(self):
        self.assertEqual(ai.persian_title({'fa_t': 'دایره', 'trt': {'Persian': 'چرخ و فلک'}}), 'دایره')

    def test_latin_answer_is_not_persian(self):
        self.assertIsNone(ai.persian_title({'trt': {'Persian': 'La ronde'}}))
        self.assertIsNone(ai.persian_title({}))


if __name__ == '__main__':
    unittest.main()
