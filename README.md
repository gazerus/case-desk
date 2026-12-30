# Case Desk

A small Windows app for keeping track of cases: what to do next, who to chase, booked interviews and deadlines.

This repository holds the app only. Cases are kept in an encrypted file on the user's own PC and are never sent here.

- **Install:** download the repository as a zip, extract it, then run `Install.cmd`. It builds the app with the C# compiler that comes with Windows.
- **Update:** choose **Update now** in the app. It reads `latest.json`, downloads `CaseDesk.cdupdate`, and installs it only if its signature is genuine.
- **What's new:** see [UPDATES.md](UPDATES.md).
- **Helping someone use it:** see the [guide](GUIDE.md), written for an AI assistant.

The part that hides names in transcripts uses [dslim/bert-base-NER](https://huggingface.co/dslim/bert-base-NER) and [ONNX Runtime Web](https://github.com/microsoft/onnxruntime) (both MIT, on the `name-finder` branch), the SCOWL word list ([copyright](SCOWL-Copyright.txt)), [Matthew Proctor's Australian postcodes](https://github.com/matthewproctor/australianpostcodes) and US Census names.
