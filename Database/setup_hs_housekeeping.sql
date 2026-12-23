-- =====================================================================
-- TeaSaleManagement (HS) -- root menu "House Keeping" (2026-12-12)
-- =====================================================================
-- VB6 HO Sales "5. House Keeping" (forms in HOFORMS1.zip). Root heading after "Enquiries & Reports"; the
-- items keep VB's own numbers: INDEX_ORA = VB's, ORDERCODE 08nn0000F = VB's 05nn0000F.
--
--   House Keeping (heading)               08000000F  HS_HKP0 6
--     Bank Transaction Upload             08060000F  HS_HKP  5   HoBankTxnUpload         trn_upload_BankVch
--     Payment Upload From Auction         08070000F  HS_HKP  6   HoAuctionPaymentUpload  trn_upload_PartyVch
--     Invoice Reco.                       08080000F  HS_HKP  7   HoInvoiceReco           upd_inv_fin
--     Brokerage Bill Reco.                08090000F  HS_HKP  8   HoBrokerageReco         upd_BK_fin_new
--     Cost Centre Accounting              08110000F  HS_HKP 11   HoCostCentreReco        upd_inv_finCost
--     Garden Ugai Transfer                08150000F  HS_HKP 15   HoGardenUgaiTransfer    trn_garden_ugai_transfer
--     E-Invoice Generation                08220000F  HS_HKP 22   HoEInvoice              frmBulkEWayBill_New (S)
--     E-Invoice Generation for Auction    08250000F  HS_HKP 25   HoEInvoiceAuction       frmBulkEWayBill_New (A)
--     A/C Posting for Export Sales (ST)   08290000F  HS_HKP 29   HoExportPosting         trn_export_inv_transfer (5SK)
--     E-Invoice Generation for Export     08300000F  HS_HKP 30   HoEInvoiceExport        frmBulkEWayBill_New (E)
--
-- Rights: CORETEAM gets AEDV on all of them for FACT_JAYA2027 and FACT_JSTIL2027. A screen needs V to open /
-- Check and A to Post. The rights row goes into <schema>.USRACS_HOSALES, or -- when the schema has no such
-- table -- into CLASSICNEW.USRACS_HOSALES with the company in SCHEMA_NM, which is where the API's menu then
-- reads it (MenuController.OracleRightsSource; FACT_JSTIL2027 on CLASSICDEV since 2026-11-30).
--
-- Run as CLASSICNEW. Adds rows only; every statement skips rows that already exist.
-- =====================================================================

-- 1. Menu rows (display columns copied from the "Enquiries & Reports" heading)
INSERT INTO VBMENU_HOSALES
       (ID, NAME, INDEX_ORA, PID, IMAGE, TAG, TYPE, SIMAGE, ORDERCODE, PRNM, PGSZ, ORNT, FNTSZ,
        FNTNM, DTLOCK, MACHINE_NO, TMPORDER, FTEXT, MENUTAG, PERDOTNETMENU, ATVDOTNETMENU, MODULE)
SELECT n.ID, n.NAME, n.INDEX_ORA, n.PID, h.IMAGE, h.TAG, n.TYPE, h.SIMAGE, n.ORDERCODE,
       h.PRNM, h.PGSZ, h.ORNT, h.FNTSZ, h.FNTNM, h.DTLOCK, h.MACHINE_NO, h.TMPORDER, h.FTEXT,
       'HS', 'Y', 'Y', 'HS'
FROM  (SELECT * FROM VBMENU_HOSALES WHERE MODULE = 'HS' AND ORDERCODE = '07000000F' AND ROWNUM = 1) h,
      (SELECT 'HS_HKP0' ID, 'House Keeping' NAME, '6' INDEX_ORA, 'JAG1' PID, NULL TYPE, '08000000F' ORDERCODE FROM dual
       UNION ALL SELECT 'HS_HKP', 'Bank Transaction Upload',           '5',  'HS_HKP0!6', 'E', '08060000F' FROM dual
       UNION ALL SELECT 'HS_HKP', 'Payment Upload From Auction',       '6',  'HS_HKP0!6', 'E', '08070000F' FROM dual
       UNION ALL SELECT 'HS_HKP', 'Invoice Reco.',                     '7',  'HS_HKP0!6', 'E', '08080000F' FROM dual
       UNION ALL SELECT 'HS_HKP', 'Brokerage Bill Reco.',              '8',  'HS_HKP0!6', 'E', '08090000F' FROM dual
       UNION ALL SELECT 'HS_HKP', 'Cost Centre Accounting',            '11', 'HS_HKP0!6', 'E', '08110000F' FROM dual
       UNION ALL SELECT 'HS_HKP', 'Garden Ugai Transfer',              '15', 'HS_HKP0!6', 'E', '08150000F' FROM dual
       UNION ALL SELECT 'HS_HKP', 'E-Invoice Generation',              '22', 'HS_HKP0!6', 'E', '08220000F' FROM dual
       UNION ALL SELECT 'HS_HKP', 'E-Invoice Generation for Auction',  '25', 'HS_HKP0!6', 'E', '08250000F' FROM dual
       UNION ALL SELECT 'HS_HKP', 'A/C Posting for Export Sales (ST)', '29', 'HS_HKP0!6', 'E', '08290000F' FROM dual
       UNION ALL SELECT 'HS_HKP', 'E-Invoice Generation for Export',   '30', 'HS_HKP0!6', 'E', '08300000F' FROM dual) n
WHERE  NOT EXISTS (SELECT 1 FROM VBMENU_HOSALES x
                   WHERE x.MODULE = 'HS' AND (x.ORDERCODE = n.ORDERCODE OR (x.ID = n.ID AND x.INDEX_ORA = n.INDEX_ORA)));

-- 2. Screen mapping (CONTROLLER = AEDV key of the MVC controller)
INSERT INTO VBMENU_DONE
       (ID, PROJECTNAME, MENUNAME, MENUCODE, CONTROLLER, ACTIONMETHOD, IS4SUBDOMAIN, MODULECODE, ISACTIVE)
SELECT (SELECT NVL(MAX(ID), 0) FROM VBMENU_DONE) + ROWNUM, 'HS', n.NAME, n.CODE, n.CTL, 'Index', 1, 'HS', 1
FROM  (SELECT '08060000F' CODE, 'HoBankTxnUpload' CTL, 'Bank Transaction Upload' NAME FROM dual
       UNION ALL SELECT '08070000F', 'HoAuctionPaymentUpload', 'Payment Upload From Auction'       FROM dual
       UNION ALL SELECT '08080000F', 'HoInvoiceReco',          'Invoice Reco.'                     FROM dual
       UNION ALL SELECT '08090000F', 'HoBrokerageReco',        'Brokerage Bill Reco.'              FROM dual
       UNION ALL SELECT '08110000F', 'HoCostCentreReco',       'Cost Centre Accounting'            FROM dual
       UNION ALL SELECT '08150000F', 'HoGardenUgaiTransfer',   'Garden Ugai Transfer'              FROM dual
       UNION ALL SELECT '08220000F', 'HoEInvoice',             'E-Invoice Generation'              FROM dual
       UNION ALL SELECT '08250000F', 'HoEInvoiceAuction',      'E-Invoice Generation for Auction'  FROM dual
       UNION ALL SELECT '08290000F', 'HoExportPosting',        'A/C Posting for Export Sales (ST)' FROM dual
       UNION ALL SELECT '08300000F', 'HoEInvoiceExport',       'E-Invoice Generation for Export'   FROM dual) n
WHERE  NOT EXISTS (SELECT 1 FROM VBMENU_DONE x WHERE x.MODULECODE = 'HS' AND x.MENUCODE = n.CODE);

-- 3. Rights for CORETEAM (back-date days 0, like its other HS rows). Open the menu page again (or log in) afterwards.
DECLARE
  PROCEDURE grant_to(p_user VARCHAR2, p_schema VARCHAR2, p_loca VARCHAR2) IS
    v_table VARCHAR2(80);
    v_count NUMBER;
  BEGIN
    SELECT COUNT(*) INTO v_count FROM ALL_TABLES WHERE OWNER = p_schema AND TABLE_NAME = 'USRACS_HOSALES';
    v_table := CASE WHEN v_count > 0 THEN p_schema ELSE 'CLASSICNEW' END || '.USRACS_HOSALES';
    EXECUTE IMMEDIATE
      'INSERT INTO ' || v_table || ' (ID, LOCA, UID_ORA, MNUID, INDEX_ORA, AEDV, EDAY, ADAY, DDAY, USER_NAME,
              USER_ENTDT, OS_USER, TERMINAL_ID, SCHEMA_NM)
       SELECT (SELECT NVL(MAX(ID), 0) FROM ' || v_table || ') + ROWNUM, :l, :u, m.ID, m.INDEX_ORA, ''AEDV'', 0, 0, 0,
              SUBSTR(USER, 1, 10), SYSDATE, SUBSTR(USER, 1, 10), ''setup_hs_housekeeping.sql'', :s
       FROM   CLASSICNEW.VBMENU_HOSALES m
       WHERE  m.MODULE = ''HS'' AND m.ID IN (''HS_HKP0'', ''HS_HKP'')
       AND    NOT EXISTS (SELECT 1 FROM ' || v_table || ' x
                          WHERE x.UID_ORA = :u2 AND x.MNUID = m.ID AND x.INDEX_ORA = m.INDEX_ORA
                          AND   UPPER(TRIM(NVL(x.SCHEMA_NM, :s2))) = :s3)'
      USING p_loca, p_user, p_schema, p_user, p_schema, p_schema;
  END;
BEGIN
  grant_to('CORETEAM', 'FACT_JAYA2027',  'JAY');
  grant_to('CORETEAM', 'FACT_JSTIL2027', 'JST');
END;
/

COMMIT;

-- 4. Verify (11 menu rows, 10 with a controller)
SELECT m.ID, m.INDEX_ORA, m.PID, m.ORDERCODE, m.NAME, m.TYPE, d.CONTROLLER, d.ISACTIVE
FROM   VBMENU_HOSALES m
LEFT JOIN VBMENU_DONE d ON d.MENUCODE = m.ORDERCODE AND d.MODULECODE = 'HS'
WHERE  m.MODULE = 'HS' AND m.ORDERCODE LIKE '08%'
ORDER  BY m.ORDERCODE;

-- =====================================================================
-- UNDO (not part of the setup)
-- =====================================================================
-- DELETE FROM FACT_JAYA2027.USRACS_HOSALES WHERE MNUID IN ('HS_HKP0', 'HS_HKP');
-- DELETE FROM CLASSICNEW.USRACS_HOSALES    WHERE MNUID IN ('HS_HKP0', 'HS_HKP');   -- or FACT_JSTIL2027's own table
-- DELETE FROM VBMENU_DONE    WHERE MODULECODE = 'HS' AND MENUCODE LIKE '08%';
-- DELETE FROM VBMENU_HOSALES WHERE MODULE = 'HS' AND ID IN ('HS_HKP0', 'HS_HKP');
-- COMMIT;
