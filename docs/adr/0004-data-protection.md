# 4. Personal data: minimise, restrict, and delete on a schedule

Date: 2026-12-14 · Status: accepted

## Context
The system holds personal data about students (name, contact details, attendance, marks) and tutor notes,
which are free text and may contain special category data such as health information. UK GDPR requires a
lawful basis, data minimisation, appropriate access control and storage limitation. All demo data is synthetic.

## Decisions
- **Minimisation:** only the fields the risk rules and tutors need. No dates of birth, addresses or protected characteristics.
- **Access:** tutors see only their own tutees; this is enforced in command and query handlers, not only in the UI.
  Reports show aggregates only. The integration API returns open alerts, not notes.
- **Explainable decisions:** every alert carries a plain-English reason and the rule that raised it. Alerts support
  a human conversation; nothing is decided automatically about a student.
- **Storage limitation:** when a student leaves, open alerts are closed. After `DataProtection:RetentionYears`
  (default 6, a common records-retention period for student files; the real value comes from the university's
  retention schedule) the nightly job anonymises the record: name, number and email are replaced, the tutor link
  is removed and tutor notes are deleted. Attendance and marks are kept without identity so statistics stay correct.
- **Secrets:** connection strings and API keys are never in the repository; in Azure they live in App Service
  configuration, and deployment uses OIDC instead of stored credentials.

## Consequences
- Anonymisation is irreversible by design; a restore from backup would be needed to recover a record within the backup window.
- Retention runs with the risk assessment job, so a failure is logged and retried on the next run.
- A production rollout would also need a DPIA, a privacy notice for students, and the Information Assurance Manager's sign-off on the retention period.
