-- =====================================================================
-- TeaSaleManagement (HS) -- bring CLASSICTRIAL's HS menu to the CLASSICDEV layout of 2026-11-19
-- =====================================================================
-- Same end state as these CLASSICDEV-only scripts, in one go: setup_hs_tasting_outturn.sql,
-- setup_hs_sample_tea.sql, setup_hs_purchase_contract_register.sql (menu part), move_hs_inputs_to_sample_tea.sql,
-- setup_hs_sale_root.sql, reorder_hs_root_menus.sql, reorder_hs_sample_sale_inputs.sql.
--
--   Sample Tea (05000000F)
--     Inputs: Tea Sample Receive, Tea Tasting, Outturn Sample Issue, Sample Drawing
--     Enquiries & Reports: Sample Gate Pass Printing, Sample Gain Loss Register
--   Sale (06000000F)
--     Inputs: Sauda, Confirmation (> Domestic), Sales Invoice (> Private, Auction), Auction Release,
--             Auction Catalogue, Withdrawl
--     Enquiries & Reports: Tax Invoice Printing, Export Invoice Printing (TT) (hidden), Auction Release Printing
--   Enquiries & Reports (07000000F): the registers + Purchase Contract Register
--   Hidden: old Inputs 02000000F, old Sales folder 03010000T (MIS 04000000F already hidden)
--
-- Kept as they are on CLASSICTRIAL (differ from CLASSICDEV): the "Masters" heading 01000000F and the TRIAL
-- menu names ("Forward Contract Entry", "Withdrawal Entry", "Forward Contract Register").
-- Existing rows keep ID / INDEX_ORA, so rights rows stay valid. The tables behind the new screens
-- (T_SAMPLE_TAST_*, T_OUTTURN_SAMPLE, T_SAMPLE_DRAW, T_TEA_PURCH_CONTRACT) already exist on CLASSICTRIAL.
-- Run as CLASSICNEW on CLASSICTRIAL. Re-runnable: existing rows / rights are skipped, moves set absolute values.
-- =====================================================================

-- 1. New menu rows (values copied from CLASSICDEV)
INSERT INTO VBMENU_HOSALES
       (ID, NAME, INDEX_ORA, PID, IMAGE, TAG, TYPE, SIMAGE, ORDERCODE, PGSZ, ORNT, FNTSZ,
        DTLOCK, TMPORDER, MENUTAG, PERDOTNETMENU, ATVDOTNETMENU, MODULE)
SELECT n.ID, n.NAME, n.IX, n.PID, 2, 0, n.TYP, 0, n.OC, 0, 0, 0, n.DTL, 0, 'HS', 'Y', 'Y', 'HS'
FROM  (SELECT 'HS_MIS' ID, 'Purchase Contract Register' NAME, '17' IX, 'HS_RPT0!2' PID, 'E' TYP, '04011700F' OC, 'Y' DTL FROM dual UNION ALL
       SELECT 'HS_SMP0', 'Sample Tea',                '4',  'JAG1',      NULL, '05000000F', NULL FROM dual UNION ALL
       SELECT 'HS_SMP',  'Inputs',                    '0',  'HS_SMP0!4', NULL, '05010000T', NULL FROM dual UNION ALL
       SELECT 'HS_INP',  'Tea Tasting Entry',         '9',  'HS_SMP!0',  'E',  '05010200T', 'Y'  FROM dual UNION ALL
       SELECT 'HS_INP',  'Outturn Sample Issue',      '11', 'HS_SMP!0',  'E',  '05010300T', 'Y'  FROM dual UNION ALL
       SELECT 'HS_SMPI', 'Sample Drawing Entry',      '0',  'HS_SMP!0',  'E',  '05010400T', 'Y'  FROM dual UNION ALL
       SELECT 'HS_SMR',  'Enquiries & Reports',       '1',  'HS_SMP0!4', NULL, '05020000T', NULL FROM dual UNION ALL
       SELECT 'HS_SMRI', 'Sample Gate Pass Printing', '0',  'HS_SMR!1',  'E',  '05020100T', 'Y'  FROM dual UNION ALL
       SELECT 'HS_SMRI', 'Sample Gain Loss Register', '1',  'HS_SMR!1',  'E',  '05020200T', 'Y'  FROM dual UNION ALL
       SELECT 'HS_SAL0', 'Sale',                      '5',  'JAG1',      NULL, '06000000F', NULL FROM dual UNION ALL
       SELECT 'HS_SL',   'Inputs',                    '0',  'HS_SAL0!5', NULL, '06010000T', NULL FROM dual UNION ALL
       SELECT 'HS_SLR',  'Enquiries & Reports',       '1',  'HS_SAL0!5', NULL, '06020000T', NULL FROM dual) n
WHERE  NOT EXISTS (SELECT 1 FROM VBMENU_HOSALES x WHERE x.MODULE = 'HS' AND x.ID = n.ID AND x.INDEX_ORA = n.IX);

-- 2. Existing rows: new position (ORDERCODE / PID)
UPDATE VBMENU_HOSALES m
   SET (ORDERCODE, PID) = (SELECT n.OC, n.PID FROM (
            SELECT 'HS_INP' ID, '8' IX, '05010100T' OC, 'HS_SMP!0' PID FROM dual UNION ALL
            SELECT 'HS_INP',  '37', '06010100T', 'HS_SL!0'   FROM dual UNION ALL
            SELECT 'HS_INP',  '3',  '06010200T', 'HS_SL!0'   FROM dual UNION ALL
            SELECT 'HS_CNF',  '0',  '06010201T', 'HS_INP!3'  FROM dual UNION ALL
            SELECT 'HS_INP',  '4',  '06010300T', 'HS_SL!0'   FROM dual UNION ALL
            SELECT 'HS_SALE', '0',  '06010301T', 'HS_INP!4'  FROM dual UNION ALL
            SELECT 'HS_SALE', '2',  '06010303T', 'HS_INP!4'  FROM dual UNION ALL
            SELECT 'HS_INP',  '5',  '06010400T', 'HS_SL!0'   FROM dual UNION ALL
            SELECT 'HS_INP',  '6',  '06010500T', 'HS_SL!0'   FROM dual UNION ALL
            SELECT 'HS_INP',  '7',  '06010600T', 'HS_SL!0'   FROM dual UNION ALL
            SELECT 'HS_RPTS', '0',  '06020100T', 'HS_SLR!1'  FROM dual UNION ALL
            SELECT 'HS_RPTS', '8',  '06020900T', 'HS_SLR!1'  FROM dual UNION ALL
            SELECT 'HS_RPTS', '12', '06021300T', 'HS_SLR!1'  FROM dual UNION ALL
            SELECT 'HS_RPT0', '2',  '07000000F', 'JAG1'      FROM dual) n
          WHERE n.ID = m.ID AND n.IX = m.INDEX_ORA)
 WHERE m.MODULE = 'HS'
   AND (m.ID, m.INDEX_ORA) IN (('HS_INP', '8'), ('HS_INP', '37'), ('HS_INP', '3'), ('HS_CNF', '0'), ('HS_INP', '4'),
                               ('HS_SALE', '0'), ('HS_SALE', '2'), ('HS_INP', '5'), ('HS_INP', '6'), ('HS_INP', '7'),
                               ('HS_RPTS', '0'), ('HS_RPTS', '8'), ('HS_RPTS', '12'), ('HS_RPT0', '2'));

-- 3. Hide the now-empty old "Inputs" heading and "Sales" report folder
UPDATE VBMENU_HOSALES SET PERDOTNETMENU = 'N', ATVDOTNETMENU = 'N'
 WHERE MODULE = 'HS' AND ((ID = 'HS_MAIN' AND INDEX_ORA = '1') OR (ID = 'HS_RPT' AND INDEX_ORA = '0'));

-- 4. Screen mapping: new screens, then every moved screen follows its new code
INSERT INTO VBMENU_DONE (ID, PROJECTNAME, MENUNAME, MENUCODE, CONTROLLER, ACTIONMETHOD, IS4SUBDOMAIN, MODULECODE, ISACTIVE)
SELECT (SELECT NVL(MAX(ID), 0) FROM VBMENU_DONE) + ROWNUM, 'HS', n.NAME, n.OC, n.CTL, 'Index', 1, 'HS', 1
FROM  (SELECT 'Purchase Contract Register' NAME, '04011700F' OC, 'PurchaseContractRegister' CTL FROM dual UNION ALL
       SELECT 'Tea Tasting Entry',         '05010200T', 'TeaTasting'             FROM dual UNION ALL
       SELECT 'Outturn Sample Issue',      '05010300T', 'OutturnSample'          FROM dual UNION ALL
       SELECT 'Sample Drawing Entry',      '05010400T', 'SampleDrawEntry'        FROM dual UNION ALL
       SELECT 'Sample Gate Pass Printing', '05020100T', 'SampleGatePassPrinting' FROM dual UNION ALL
       SELECT 'Sample Gain Loss Register', '05020200T', 'SampleGainLossRegister' FROM dual) n
WHERE  NOT EXISTS (SELECT 1 FROM VBMENU_DONE x WHERE x.MODULECODE = 'HS' AND x.CONTROLLER = n.CTL);

UPDATE VBMENU_DONE d
   SET MENUCODE = (SELECT n.OC FROM (
            SELECT 'TeaSampleReceive' CTL, '05010100T' OC FROM dual UNION ALL
            SELECT 'SaudaEntry',             '06010100T' FROM dual UNION ALL
            SELECT 'DomesticConfirmation',   '06010201T' FROM dual UNION ALL
            SELECT 'PrivateSaleInvoice',     '06010301T' FROM dual UNION ALL
            SELECT 'AuctionSaleInvoice',     '06010303T' FROM dual UNION ALL
            SELECT 'AuctionRelease',         '06010400T' FROM dual UNION ALL
            SELECT 'AuctionCatalogue',       '06010500T' FROM dual UNION ALL
            SELECT 'WithdrawlEntry',         '06010600T' FROM dual UNION ALL
            SELECT 'TaxInvoicePrinting',     '06020100T' FROM dual UNION ALL
            SELECT 'ExportInvoicePrinting',  '06020900T' FROM dual UNION ALL
            SELECT 'AuctionReleasePrinting', '06021300T' FROM dual) n
          WHERE n.CTL = d.CONTROLLER)
 WHERE d.MODULECODE = 'HS'
   AND d.CONTROLLER IN ('TeaSampleReceive', 'SaudaEntry', 'DomesticConfirmation', 'PrivateSaleInvoice',
                        'AuctionSaleInvoice', 'AuctionRelease', 'AuctionCatalogue', 'WithdrawlEntry',
                        'TaxInvoicePrinting', 'ExportInvoicePrinting', 'AuctionReleasePrinting');

-- 5. Rights: CORETEAM, AEDV, back-date days 0, on the 12 new rows, in both HS schemas
INSERT INTO FACT_JAYA2027.USRACS_HOSALES
       (ID, LOCA, UID_ORA, MNUID, INDEX_ORA, AEDV, EDAY, ADAY, DDAY, USER_NAME, USER_ENTDT,
        OS_USER, TERMINAL_ID, SCHEMA_NM)
SELECT (SELECT NVL(MAX(ID), 0) FROM FACT_JAYA2027.USRACS_HOSALES) + ROWNUM,
       'JAY', 'CORETEAM', m.ID, m.INDEX_ORA, 'AEDV', 0, 0, 0, USER, SYSDATE,
       USER, 'CLASSICTRIAL_sync_hs_menu', 'FACT_JAYA2027'
FROM   VBMENU_HOSALES m
WHERE  m.MODULE = 'HS'
AND    (m.ID, m.INDEX_ORA) IN (('HS_MIS', '17'), ('HS_SMP0', '4'), ('HS_SMP', '0'), ('HS_INP', '9'), ('HS_INP', '11'),
                               ('HS_SMPI', '0'), ('HS_SMR', '1'), ('HS_SMRI', '0'), ('HS_SMRI', '1'), ('HS_SAL0', '5'),
                               ('HS_SL', '0'), ('HS_SLR', '1'))
AND    NOT EXISTS (SELECT 1 FROM FACT_JAYA2027.USRACS_HOSALES x
                   WHERE x.UID_ORA = 'CORETEAM' AND x.MNUID = m.ID AND x.INDEX_ORA = m.INDEX_ORA);

INSERT INTO FACT_JSTIL2027.USRACS_HOSALES
       (ID, LOCA, UID_ORA, MNUID, INDEX_ORA, AEDV, EDAY, ADAY, DDAY, USER_NAME, USER_ENTDT,
        OS_USER, TERMINAL_ID, SCHEMA_NM)
SELECT (SELECT NVL(MAX(ID), 0) FROM FACT_JSTIL2027.USRACS_HOSALES) + ROWNUM,
       'JST', 'CORETEAM', m.ID, m.INDEX_ORA, 'AEDV', 0, 0, 0, USER, SYSDATE,
       USER, 'CLASSICTRIAL_sync_hs_menu', 'FACT_JSTIL2027'
FROM   VBMENU_HOSALES m
WHERE  m.MODULE = 'HS'
AND    (m.ID, m.INDEX_ORA) IN (('HS_MIS', '17'), ('HS_SMP0', '4'), ('HS_SMP', '0'), ('HS_INP', '9'), ('HS_INP', '11'),
                               ('HS_SMPI', '0'), ('HS_SMR', '1'), ('HS_SMRI', '0'), ('HS_SMRI', '1'), ('HS_SAL0', '5'),
                               ('HS_SL', '0'), ('HS_SLR', '1'))
AND    NOT EXISTS (SELECT 1 FROM FACT_JSTIL2027.USRACS_HOSALES x
                   WHERE x.UID_ORA = 'CORETEAM' AND x.MNUID = m.ID AND x.INDEX_ORA = m.INDEX_ORA);

COMMIT;

-- 6. Verify
SELECT m.ID, m.INDEX_ORA, m.PID, m.ORDERCODE, m.NAME, m.PERDOTNETMENU, d.CONTROLLER
FROM   VBMENU_HOSALES m
LEFT JOIN VBMENU_DONE d ON d.MENUCODE = m.ORDERCODE AND d.MODULECODE = 'HS'
WHERE  m.MODULE = 'HS'
ORDER  BY m.ORDERCODE;

-- 7. (added 2026-11-19 at the user's request) hide TRIAL's empty "Masters" heading, as on CLASSICDEV
UPDATE VBMENU_HOSALES SET PERDOTNETMENU = 'N', ATVDOTNETMENU = 'N'
 WHERE MODULE = 'HS' AND ID = 'HS_MST0' AND INDEX_ORA = '0'
   AND NOT EXISTS (SELECT 1 FROM VBMENU_HOSALES x WHERE x.MODULE = 'HS' AND x.PID = 'HS_MST0!0');

COMMIT;
