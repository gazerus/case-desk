# Page reader for Case Desk

Case Desk downloads `part1.bin` once and checks it against a fingerprint. It reads PDFs, scans and photos on the person's own computer.

It holds PDF.js 5.4.530, with its OpenJPEG and qcms parts, and Tesseract 5.3.4 with Leptonica 1.82.0, compiled to WebAssembly, plus Tesseract's English language file. Tesseract is unchanged apart from its processor check, which is switched off for WebAssembly. The licences are in `licences`.
