-- =====================================================================
-- TeaSaleManagement (HS) -- DEMO gets the same HS menu rights as CORETEAM on CLASSICTRIAL (2026-11-19)
-- =====================================================================
-- CLASSICTRIAL's only HS login (CLASSIC_CONTROL MODULE 'HS') is HEAD_OFFICE / FACT_JSTIL2027, and DEMO already has
-- its HS unit link there (USER_SCHEMA_LINK FACT_JSTIL2027 / JSTI / HS) plus 21 of CORETEAM's HS rights rows. This adds
-- every HS row CORETEAM has and DEMO lacks (the Sample Tea / Sale menus, Tasting, Outturn, Sample Draw, the sample
-- reports, Tea Purchase / Purchase Contract Register), with CORETEAM's AEDV and back-date days.
-- Run as CLASSICNEW on CLASSICTRIAL. Re-runnable: rows DEMO already has are skipped.
-- DEMO must open the menu page (or log in again) before the new rights apply.
-- =====================================================================
INSERT INTO FACT_JSTIL2027.USRACS_HOSALES
       (ID, LOCA, UID_ORA, MNUID, INDEX_ORA, AEDV, EDAY, ADAY, DDAY, USER_NAME, USER_ENTDT,
        OS_USER, TERMINAL_ID, SCHEMA_NM)
SELECT (SELECT NVL(MAX(ID), 0) FROM FACT_JSTIL2027.USRACS_HOSALES) + ROWNUM,
       c.LOCA, 'DEMO', c.MNUID, c.INDEX_ORA, c.AEDV, c.EDAY, c.ADAY, c.DDAY, USER, SYSDATE,
       USER, 'CLASSICTRIAL_hs_rights_demo', 'FACT_JSTIL2027'
FROM   FACT_JSTIL2027.USRACS_HOSALES c
WHERE  c.UID_ORA = 'CORETEAM'
AND    EXISTS (SELECT 1 FROM VBMENU_HOSALES m WHERE m.MODULE = 'HS' AND m.ID = c.MNUID AND m.INDEX_ORA = c.INDEX_ORA)
AND    NOT EXISTS (SELECT 1 FROM FACT_JSTIL2027.USRACS_HOSALES x
                   WHERE x.UID_ORA = 'DEMO' AND x.MNUID = c.MNUID AND x.INDEX_ORA = c.INDEX_ORA);

COMMIT;

-- Verify: DEMO and CORETEAM should hold the same HS rows
SELECT UID_ORA, COUNT(*) FROM FACT_JSTIL2027.USRACS_HOSALES
WHERE  UID_ORA IN ('CORETEAM', 'DEMO') AND MNUID LIKE 'HS%' GROUP BY UID_ORA;
