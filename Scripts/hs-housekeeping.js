/*
 * Shared behaviour of the HS "House Keeping" screens (Invoice Reco, Brokerage Reco, Cost Centre, uploads, Garden Ugai
 * Transfer, Export posting, E-Invoice). Built on the master-screen design (Content/master-screen): amFormMaster makes the
 * toolbar (Close first) + title + the "Parameters" section; Hk.page adds the "Result" section below it.
 *
 *   Hk.page({ title, subtitle, icon, buttons, closeUrl })         Hk.post(url, body) -> promise of the API data
 *   Hk.remotePicker({ id, url, fields, key, name, nameId, onPick, params })
 *   Hk.vouchers('#el', vouchers)   Hk.errors('#el', list)   Hk.summary('#el', [[label, value, isError]])
 *   Hk.enable('#btn', bool)        Hk.alert(msg)   Hk.confirm(msg, yesFn)   Hk.f2 / Hk.f3 / Hk.esc
 */
(function ($, window) {
    "use strict";

    var title = "House Keeping";

    function esc(s) { return $("<div>").text(s == null ? "" : String(s)).html(); }
    function f2(v) { var n = Number(v || 0); return n.toLocaleString("en-IN", { minimumFractionDigits: 2, maximumFractionDigits: 2 }); }
    function f3(v) { var n = Number(v || 0); return n.toLocaleString("en-IN", { minimumFractionDigits: 3, maximumFractionDigits: 3 }); }

    function alertBox(msg, type) {
        if ($.confirm) $.confirm({ title: title, type: type || "red", content: esc(msg).replace(/\n/g, "<br/>"), typeAnimated: true, buttons: { Okay: function () { } } });
        else window.alert(msg);
    }

    function confirmBox(msg, yes) {
        if (!$.confirm) { if (window.confirm(msg)) yes(); return; }
        $.confirm({
            title: title, type: "orange", content: esc(msg).replace(/\n/g, "<br/>"), typeAnimated: true,
            buttons: { Yes: { btnClass: "btn-blue", action: function () { yes(); } }, No: function () { } }
        });
    }

    function enable(sel, on) {
        $(sel).css({ "pointer-events": on ? "" : "none", opacity: on ? "" : "0.5" }).attr("aria-disabled", on ? null : "true");
    }

    // The page: amFormMaster around #hkForm, then the Result section (#hkResultPanel) in the same accordion.
    function page(o) {
        title = o.title || title;
        if ($.fx) $.fx.off = true;      // the jquery-confirm boxes fade in; with the pane hidden the fade never ends
        amFormMaster({
            title: o.title, subtitle: o.subtitle, icon: o.icon, section: o.section || "Parameters",
            before: "#hkAnchor", content: "#hkForm", buttons: o.buttons || [], closeUrl: o.closeUrl
        });
        var $panel = $("#hkResultPanel");
        if ($panel.length) {
            $("#accordion").append($panel.show());
            if (window.amAddSectionBar) amAddSectionBar($("#hkResultBody"), "Result", true);
            $panel.attr("data-am-status", "off");
        }
        if (window.amSetMode) amSetMode("view");
        $("#amMode").text(o.mode || "VIEW");
    }

    // HTTP 440 = the session is gone (SessionRequiredAttribute): its own message, then back to the login.
    function failure(x) {
        var r = x.responseJSON;
        if (r && r.sessionExpired) { setTimeout(function () { window.location.reload(); }, 2500); return r; }
        return { message: "The request failed (" + x.status + ")." };
    }

    function post(url, body) {
        var d = $.Deferred();
        $.ajax({ url: url, type: "POST", contentType: "application/json", data: JSON.stringify(body || {}) })
            .done(function (r) {
                if (r && r.sessionExpired) { alertBox(r.message || "Your session has expired.", "red"); setTimeout(function () { window.location.reload(); }, 2500); d.reject(r); return; }
                if (!r || !r.success) { d.reject({ message: (r && r.message) || "The request failed." }); return; }
                d.resolve(r.data);
            })
            .fail(function (x) { d.reject(failure(x)); });
        return d.promise();
    }

    function postForm(url, formData) {
        var d = $.Deferred();
        $.ajax({ url: url, type: "POST", data: formData, processData: false, contentType: false })
            .done(function (r) {
                if (r && r.sessionExpired) { alertBox(r.message || "Your session has expired."); d.reject(r); return; }
                if (!r || !r.success) { d.reject({ message: (r && r.message) || "The request failed." }); return; }
                d.resolve(r.data);
            })
            .fail(function (x) { d.reject(failure(x)); });
        return d.promise();
    }

    /*
     * A lookup box searched on the server (jquery.inputpicker with url): the API matches the typed text against
     * every column shown. o.key = the field saved in the box, o.name = the field shown beside it (#nameId).
     */
    function remotePicker(o) {
        var fresh = $("#" + o.id)[0].outerHTML, $in;
        function params() { return $.extend({}, typeof o.params === "function" ? o.params() : (o.params || {})); }
        function build() {
            if ($in.data("inputpicker")) return;
            $(".inputpicker-wrapped-list").hide();
            $in.inputpicker({
                url: o.url, urlParam: params(), fields: o.fields, fieldText: o.key, fieldValue: o.key, headShow: true, filterOpen: true,
                autoOpen: true, pagination: false, width: o.width || "560px", height: "260px", urlDelay: 0.3
            });
            $in.on("change.hk", resolveName);
            // The plugin hides this box behind its own one, which stays disabled until the first list has come: then the
            // cursor goes there and the list opens (otherwise the first click only builds it and typing is lost).
            var tries = 0, t = setInterval(function () {
                var $box = $in.data("inputpicker-input");
                if ($box && !$box.prop("disabled")) { clearInterval(t); $box.trigger("focus"); $in.inputpicker("show"); }
                else if (++tries > 200) clearInterval(t);
            }, 50);
        }
        function resolveName() {
            var v = $.trim($in.val() || "");
            if (!v) { $("#" + o.nameId).text(""); if (o.onPick) o.onPick(null); return; }
            $.getJSON(o.url, $.extend(params(), { q: v })).done(function (r) {
                var rows = (r && r.data) || [], hit = null;
                $.each(rows, function (_, x) { if (String(x[o.key]).toUpperCase() === v.toUpperCase()) { hit = x; return false; } });
                $("#" + o.nameId).text(hit ? hit[o.key] + " - " + (hit[o.name] || "") : "Not found");
                if (o.onPick) o.onPick(hit);
            });
        }
        function bind() {
            $in = $("#" + o.id);
            $in.on("focus.hk click.hk", build);
        }
        bind();
        return {
            // Back to an empty, unbuilt box (its list depends on another field that changed).
            reset: function () {
                $in.next(".inputpicker-overflow-hidden").remove();
                $in.replaceWith(fresh);
                $("#" + o.nameId).text("");
                bind();
            }
        };
    }

    function summary(sel, chips) {
        $(sel).html($.map(chips, function (c) {
            return '<span class="hk-chip' + (c[2] ? " err" : "") + '">' + esc(c[0]) + ": <b>" + esc(c[1]) + "</b></span>";
        }).join(""));
    }

    function errors(sel, list) {
        list = list || [];
        if (!list.length) { $(sel).hide().empty(); return; }
        $(sel).show().html("<ul style='margin:0;padding-left:16px'>" + $.map(list, function (e) {
            if (typeof e === "string") return "<li>" + esc(e) + "</li>";
            return "<li>" + (e.ROWNO ? "Row " + esc(e.ROWNO) + ": " : "") + esc(e.MESSAGE) + "</li>";
        }).join("") + "</ul>");
    }

    // Vouchers of a Check / Post: one row per voucher, "+" shows its legs.
    function vouchers(sel, list) {
        list = list || [];
        var html = ['<div class="hk-grid-wrap"><table class="hk-grid"><thead><tr><th></th><th>Voucher No</th><th>Date</th><th>Source</th><th>Narration</th>' +
            '<th class="num">Debit</th><th class="num">Credit</th></tr></thead><tbody>'];
        if (!list.length) html.push('<tr><td colspan="7" class="hk-empty">No vouchers.</td></tr>');
        var dr = 0, cr = 0;
        $.each(list, function (i, v) {
            dr += Number(v.DEBIT || 0); cr += Number(v.CREDIT || 0);
            html.push('<tr><td><span class="hk-toggle" data-i="' + i + '">+</span></td><td class="code">' + esc(v.VOU_NO) + "</td><td>" + esc(v.VOU_DT) +
                "</td><td>" + esc(v.SOURCE) + '</td><td title="' + esc(v.NARRATION) + '" style="max-width:420px;overflow:hidden;text-overflow:ellipsis">' + esc(v.NARRATION) +
                '</td><td class="num">' + f2(v.DEBIT) + '</td><td class="num">' + f2(v.CREDIT) + "</td></tr>");
            var legs = ['<table class="hk-grid"><thead><tr><th>Dr/Cr</th><th>A/c Code</th><th>Sub Code</th><th>A/c Name</th><th>Ref</th><th>Cost Centre</th>' +
                '<th class="num">Qty</th><th class="num">Amount</th></tr></thead><tbody>'];
            $.each(v.LEGS || [], function (_, l) {
                legs.push("<tr><td>" + esc(l.DRCR) + '</td><td class="code">' + esc(l.ACODE) + '</td><td class="code">' + esc(l.SUBCODE) + "</td><td>" + esc(l.ACNAME) +
                    '</td><td class="code">' + esc(l.REF_ORA) + '</td><td class="code">' + esc(l.COST_CENTRE) + '</td><td class="num">' + (Number(l.QTY) ? f3(l.QTY) : "") +
                    '</td><td class="num">' + f2(l.AMOUNT) + "</td></tr>");
            });
            legs.push("</tbody></table>");
            html.push('<tr class="hk-legs" id="hkLegs' + i + '" style="display:none"><td colspan="7">' + legs.join("") + "</td></tr>");
        });
        html.push('</tbody><tfoot><tr><td colspan="5">Showing ' + list.length + ' voucher(s)</td><td class="num">' + f2(dr) + '</td><td class="num">' + f2(cr) + "</td></tr></tfoot></table></div>");
        $(sel).html(html.join(""));
    }

    $(document).on("click", ".hk-toggle", function () {
        var $t = $(this), $row = $("#hkLegs" + $t.data("i"));
        $row.toggle();
        $t.text($row.is(":visible") ? "-" : "+");
    });

    window.Hk = {
        page: page, post: post, postForm: postForm, remotePicker: remotePicker, summary: summary, errors: errors, vouchers: vouchers,
        enable: enable, alert: alertBox, confirm: confirmBox, esc: esc, f2: f2, f3: f3
    };
})(jQuery, window);
