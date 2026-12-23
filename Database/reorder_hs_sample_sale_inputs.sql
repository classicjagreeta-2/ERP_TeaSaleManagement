-- =====================================================================
-- TeaSaleManagement (HS) -- order of "Sample Tea > Inputs" and "Sale > Inputs" (2026-11-19)
-- =====================================================================
-- Sauda Entry and Confirmation Entry move from Sample Tea > Inputs to the top of Sale > Inputs; Sample
-- Drawing goes to the end of Sample Tea > Inputs. Items are shown in ORDERCODE order, so only ORDERCODE
-- (and PID for the two moved items) changes; VBMENU_DONE.MENUCODE follows. ID / INDEX_ORA are not changed,
-- so every user's rights rows (USRACS_HOSALES: MNUID + INDEX_ORA) stay valid.
--
--   Sample Tea > Inputs (05010000T, HS_SMP!0)
--     1 Tea Sample Receive Entry   HS_INP 8    05010100T   was 05010200T
--     2 Tea Tasting Entry          HS_INP 9    05010200T   was 05010300T
--     3 Outturn Sample Issue       HS_INP 11   05010300T   was 05010400T
--     4 Sample Drawing Entry       HS_SMPI 0   05010400T   was 05010100T
--   Sale > Inputs (06010000T, HS_SL!0)
--     1 Sauda Entry                HS_INP 37   06010100T   was 05010500T (PID HS_SMP!0 -> HS_SL!0)
--     2 Confirmation Entry         HS_INP 3    06010200T   was 05010600T (PID HS_SMP!0 -> HS_SL!0, folder)
--         Domestic                 HS_CNF 0    06010201T   was 05010601T
--     3 Sales Invoice Entry        HS_INP 4    06010300T   was 06010100T (folder)
--         Private Sale             HS_SALE 0   06010301T   was 06010101T
--         Auction Sale             HS_SALE 2   06010303T   was 06010103T
--     4 Auction Release            HS_INP 5    06010400T   was 06010200T
--     5 Auction Catalogue Entry    HS_INP 6    06010500T   was 06010300T
--     6 Withdrawl Entry            HS_INP 7    06010600T   was 06010400T
--
-- Rows are matched by ID + INDEX_ORA (menu) and CONTROLLER (VBMENU_DONE), not by the old code, so the
-- script is re-runnable. Folders (Confirmation, Sales Invoice) have no VBMENU_DONE row.
-- Run as CLASSICNEW.
-- =====================================================================

-- 1. Menu rows: new ORDERCODE; Sauda / Confirmation move under Sale > Inputs
UPDATE VBMENU_HOSALES m
   SET ORDERCODE = (SELECT n.NEWC FROM (
                      SELECT 'HS_INP' ID, '8' IX, '05010100T' NEWC FROM dual UNION ALL
                      SELECT 'HS_INP', '9', '05010200T' FROM dual UNION ALL
                      SELECT 'HS_INP', '11', '05010300T' FROM dual UNION ALL
                      SELECT 'HS_SMPI', '0', '05010400T' FROM dual UNION ALL
                      SELECT 'HS_INP', '37', '06010100T' FROM dual UNION ALL
                      SELECT 'HS_INP', '3', '06010200T' FROM dual UNION ALL
                      SELECT 'HS_CNF', '0', '06010201T' FROM dual UNION ALL
                      SELECT 'HS_INP', '4', '06010300T' FROM dual UNION ALL
                      SELECT 'HS_SALE', '0', '06010301T' FROM dual UNION ALL
                      SELECT 'HS_SALE', '2', '06010303T' FROM dual UNION ALL
                      SELECT 'HS_INP', '5', '06010400T' FROM dual UNION ALL
                      SELECT 'HS_INP', '6', '06010500T' FROM dual UNION ALL
                      SELECT 'HS_INP', '7', '06010600T' FROM dual) n
                    WHERE n.ID = m.ID AND n.IX = m.INDEX_ORA),
       PID = CASE WHEN m.ID = 'HS_INP' AND m.INDEX_ORA IN ('37', '3') THEN 'HS_SL!0' ELSE m.PID END
 WHERE m.MODULE = 'HS'
   AND (m.ID, m.INDEX_ORA) IN (('HS_INP', '8'), ('HS_INP', '9'), ('HS_INP', '11'), ('HS_SMPI', '0'),
                               ('HS_INP', '37'), ('HS_INP', '3'), ('HS_CNF', '0'), ('HS_INP', '4'),
                               ('HS_SALE', '0'), ('HS_SALE', '2'), ('HS_INP', '5'), ('HS_INP', '6'),
                               ('HS_INP', '7'));

-- 2. Screen mapping follows the code
UPDATE VBMENU_DONE d
   SET MENUCODE = (SELECT n.NEWC FROM (
                      SELECT 'TeaSampleReceive' CTL, '05010100T' NEWC FROM dual UNION ALL
                      SELECT 'TeaTasting', '05010200T' FROM dual UNION ALL
                      SELECT 'OutturnSample', '05010300T' FROM dual UNION ALL
                      SELECT 'SampleDrawEntry', '05010400T' FROM dual UNION ALL
                      SELECT 'SaudaEntry', '06010100T' FROM dual UNION ALL
                      SELECT 'DomesticConfirmation', '06010201T' FROM dual UNION ALL
                      SELECT 'PrivateSaleInvoice', '06010301T' FROM dual UNION ALL
                      SELECT 'AuctionSaleInvoice', '06010303T' FROM dual UNION ALL
                      SELECT 'AuctionRelease', '06010400T' FROM dual UNION ALL
                      SELECT 'AuctionCatalogue', '06010500T' FROM dual UNION ALL
                      SELECT 'WithdrawlEntry', '06010600T' FROM dual) n
                    WHERE n.CTL = d.CONTROLLER)
 WHERE d.MODULECODE = 'HS'
   AND d.CONTROLLER IN ('TeaSampleReceive', 'TeaTasting', 'OutturnSample', 'SampleDrawEntry', 'SaudaEntry',
                        'DomesticConfirmation', 'PrivateSaleInvoice', 'AuctionSaleInvoice', 'AuctionRelease',
                        'AuctionCatalogue', 'WithdrawlEntry');

COMMIT;

-- 3. Verify
SELECT m.ID, m.INDEX_ORA, m.PID, m.ORDERCODE, m.NAME, m.PERDOTNETMENU, d.CONTROLLER
FROM   VBMENU_HOSALES m
LEFT JOIN VBMENU_DONE d ON d.MENUCODE = m.ORDERCODE AND d.MODULECODE = 'HS'
WHERE  m.MODULE = 'HS' AND (m.ORDERCODE LIKE '05%' OR m.ORDERCODE LIKE '06%')
ORDER  BY m.ORDERCODE;

-- =====================================================================
-- UNDO (not part of the setup): run steps 1 and 2 with the old codes (the "was" column above), and PID
-- 'HS_SMP!0' for HS_INP 37 / HS_INP 3; COMMIT.
-- =====================================================================
