# Name finder for Case Desk

Case Desk downloads these three parts once, the first time names are hidden in a transcript, and checks each one before using it. Together they are:

- [ONNX Runtime Web](https://github.com/microsoft/onnxruntime) 1.31.1, WebAssembly build (MIT)
- [dslim/bert-base-NER](https://huggingface.co/dslim/bert-base-NER) (MIT), converted to a smaller ONNX model

It runs on the user's own computer. No case information is ever sent here.
