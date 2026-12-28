"""Verify the current four-variant 4_4 rather than the retired single-variant manifest."""
from pathlib import Path
import runpy
runpy.run_path(str(Path(__file__).with_name('verify_four.py')),run_name='__main__')