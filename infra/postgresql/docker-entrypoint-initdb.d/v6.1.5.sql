\connect featbit

-- https://github.com/featbit/featbit/pull/1160
-- Flag schedule Applying claims are owned through a token stamped by the same
-- conditional UPDATE that flips PendingExecution to Applying. The column backs
-- FlagSchedule.ClaimToken; existing schedules have no active claim.
ALTER TABLE flag_schedules
    ADD COLUMN IF NOT EXISTS claim_token uuid;
