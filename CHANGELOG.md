# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this project
adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Added row-level multitenancy for EF Core: an ambient tenant scope, global query filters, a SaveChanges interceptor that stamps inserts and rejects cross-tenant changes, a raw-SQL command interceptor, and a tenant leak test suite.
- Initial project structure from the factory utility template.
