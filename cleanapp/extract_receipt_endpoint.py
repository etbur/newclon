"""
Add this endpoint to your Flask server (app.py or routes.py).

Requirements:
  pip install pytesseract pillow
  Also install Tesseract OCR: https://github.com/UB-Mannheim/tesseract/wiki

Usage: POST /api/mobile/extract-receipt
  multipart/form-data with field 'image'
Returns JSON: { kg, wereda_name, wereda_id, mahberat_name, mahberat_id }
"""

import re
import io
from flask import request, jsonify
from PIL import Image
import pytesseract

# If on Windows, set Tesseract path:
# pytesseract.pytesseract.tesseract_cmd = r'C:\Program Files\Tesseract-OCR\tesseract.exe'


@app.route('/api/mobile/extract-receipt', methods=['POST'])
def extract_receipt():
    if 'image' not in request.files:
        return jsonify({'error': 'No image provided'}), 400

    try:
        image_file = request.files['image']
        image = Image.open(io.BytesIO(image_file.read()))

        # OCR — try Amharic + English (add 'amh' if Tesseract Amharic data is installed)
        text = pytesseract.image_to_string(image, lang='eng')

        result = {
            'kg': None,
            'wereda_name': None,
            'wereda_id': None,
            'mahberat_name': None,
            'mahberat_id': None,
        }

        # ── Extract KG ─────────────────────────────────────────────
        kg_patterns = [
            r'(\d+(?:\.\d+)?)\s*(?:kg|kilo(?:gram)?s?)',
            r'weight[:\s]+(\d+(?:\.\d+)?)',
            r'(?:net|gross|total)[:\s]*(\d+(?:\.\d+)?)\s*(?:kg)?',
            r'(\d+(?:\.\d+)?)\s*ኪ(?:ሎ)?',  # Amharic KG
        ]
        for pat in kg_patterns:
            m = re.search(pat, text, re.IGNORECASE)
            if m:
                result['kg'] = float(m.group(1))
                break

        # ── Extract Wereda ─────────────────────────────────────────
        # Query DB for all weredas and fuzzy-match against OCR text
        from models import Wereda  # adjust to your actual model import
        weredas = Wereda.query.all()
        text_lower = text.lower()
        for w in weredas:
            if w.name.lower() in text_lower:
                result['wereda_name'] = w.name
                result['wereda_id'] = w.id
                break

        # ── Extract Mahberat ───────────────────────────────────────
        from models import Mahberat  # adjust to your actual model import
        mahberats = Mahberat.query.all()
        for m in mahberats:
            if m.name.lower() in text_lower:
                result['mahberat_name'] = m.name
                result['mahberat_id'] = m.id
                break

        return jsonify(result)

    except Exception as e:
        return jsonify({'error': str(e)}), 500
