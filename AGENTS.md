# Repository rules

- After an approved product code fix, increment the patch version and build a new local installer before handoff. Use `build.ps1 -AllowUnconfiguredLicensing` only for local testing, and never publish an installer built with unconfigured licensing.
