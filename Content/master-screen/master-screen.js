/* Master screen helpers (pair with master-screen.css). Needs jQuery; Select2 for amGridSelect.
   - amGridSelect:    multi-column Select2 dropdowns open as a grid (header row + aligned columns)
   - amSectionStatus: status chip on the right of each accordion section bar
   - amSetMode:       VIEW / NEW / EDIT badge at the right end of the toolbar (#amMode)
   - amInitNavHide:   hide the app side menu; the thin strip (#amNavStrip) at the left edge opens it */
(function (window, $) {
    'use strict';

    // headers: column titles. opts.cols: CSS grid-template-columns (default "130px 1fr").
    // opts.columns(d): returns the cell texts for one option (default [id, desc || text]).
    function amGridSelect(selector, headers, opts) {
        opts = opts || {};
        var $sel = $(selector);
        $sel.each(function () {
            var $one = $(this);
            var s2 = $one.data('select2');
            if (!s2 || $one.data('amGrid')) return;
            $one.data('amGrid', true);

            s2.$dropdown.addClass('am-dd');
            var cols = opts.cols || (headers.length > 2 ? '120px 110px 1fr' : null);
            if (cols) s2.$dropdown[0].style.setProperty('--am-dd-cols', cols);

            var columns = opts.columns || function (d) { return [d.id, d.desc || d.text || '']; };

            s2.options.set('templateResult', function (d) {
                if (d.loading || !d.id) return d.text;
                var $row = $('<div class="am-dd-row"></div>');
                columns(d).forEach(function (c, i) {
                    $('<span></span>').addClass(i === 0 ? 'am-dd-code' : '').text(c == null ? '' : c).appendTo($row);
                });
                return $row;
            });

            $one.on('select2:open', function () {
                var $results = s2.$dropdown.find('.select2-results');
                if (!$results.children('.am-dd-head').length) {
                    var $head = $('<div class="am-dd-head"></div>');
                    headers.forEach(function (h) { $head.append($('<span></span>').text(h)); });
                    $results.prepend($head);
                }
            });
        });
    }

    // A field is required when its label carries a red "*".
    function amIsRequired($field) {
        return $field.closest('div').find('label span').filter(function () {
            return /red/i.test(this.getAttribute('style') || '') && $(this).text().indexOf('*') >= 0;
        }).length > 0;
    }

    function amChip($toggle) {
        var $chip = $toggle.children('.am-sec-status');
        if (!$chip.length) { $chip = $('<span class="am-sec-status"></span>').appendTo($toggle); }
        return $chip;
    }

    // Sections whose .panel has data-am-rows="<label>" count table rows that have a value picked
    // ("3 accounts" / "None"); the others count filled fields (Not filled / x of n filled / n required / Complete).
    function amSectionStatus() {
        $('#accordion > .panel').each(function () {
            var $panel = $(this);
            var $toggle = $panel.find('.panel-heading .accordion-toggle').first();
            var $chip = amChip($toggle);
            var rowsLabel = $panel.data('am-rows');
            if ($panel.attr('data-am-status') === 'off') { $chip.hide(); return; }

            if (rowsLabel) {
                var n = $panel.find('.panel-collapse table tbody tr').filter(function () {
                    return $(this).find('select').filter(function () { return !!$(this).val(); }).length > 0;
                }).length;
                $chip.removeClass('am-st-done am-st-part am-st-req')
                    .addClass(n ? 'am-st-done' : '')
                    .text(n ? n + ' ' + rowsLabel : 'None').show();
                return;
            }

            var $fields = $panel.children('.panel-collapse')
                .find('input, select, textarea')
                .not('[type=hidden], [type=radio], [type=checkbox], [type=button], [type=submit], .select2-search__field, .inputpicker-input');

            var total = 0, filled = 0, reqMissing = 0;
            $fields.each(function () {
                var v = $(this).val();
                total++;
                if (v !== null && v !== undefined && $.trim(String(v)) !== '') { filled++; }
                else if (amIsRequired($(this))) { reqMissing++; }
            });

            if (!total) { $chip.hide(); return; }

            var cls, text;
            if (filled === 0) { cls = ''; text = 'Not filled'; }
            else if (reqMissing > 0) { cls = 'am-st-req'; text = reqMissing + ' required'; }
            else if (filled === total) { cls = 'am-st-done'; text = 'Complete'; }
            else { cls = 'am-st-part'; text = filled + ' of ' + total + ' filled'; }

            $chip.removeClass('am-st-done am-st-part am-st-req').addClass(cls).text(text).show();
        });
    }

    function amInitSectionStatus() {
        if (window._amStatusInit) { amSectionStatus(); return; }
        window._amStatusInit = true;
        $(document).on('input change', '#accordion input, #accordion select, #accordion textarea', amSectionStatus);
        $(document).ajaxStop(amSectionStatus);
        amSectionStatus();
    }

    function amSetMode(mode) {
        $('#amMode').text(String(mode).toUpperCase())
            .removeClass('am-mode-new am-mode-edit')
            .addClass(mode === 'new' ? 'am-mode-new' : mode === 'edit' ? 'am-mode-edit' : '');
    }

    // The app side menu is hidden while a master is open; the thin strip at the left edge shows it
    // as an overlay, and clicking anywhere outside the menu (or Esc) hides it again.
    function amInitNavHide() {
        var prevType = null;

        function open() {
            var $p = $('#pcoded');
            document.body.style.setProperty('--am-hdr-h', ($('.pcoded-header').outerHeight() || 70) + 'px');
            prevType = $p.attr('vertical-nav-type');
            $p.attr('vertical-nav-type', 'expanded');   // show the full menu, not the icon-only one
            $('body').addClass('am-nav-open');
        }
        function close() {
            if (!$('body').hasClass('am-nav-open')) return;
            $('body').removeClass('am-nav-open');
            if (prevType) $('#pcoded').attr('vertical-nav-type', prevType);
        }

        $('body').addClass('am-nav-hidden');
        $('#amNavStrip').on('click', function (e) { e.stopPropagation(); open(); });
        $(document).on('click', function (e) {
            if (!$(e.target).closest('.pcoded-navbar, #mobile-collapse, #amNavStrip').length) close();
        });
        $(document).on('keydown', function (e) { if (e.key === 'Escape') close(); });
        $('#mobile-collapse').on('click', function (e) {
            e.preventDefault();
            e.stopImmediatePropagation();
            if ($('body').hasClass('am-nav-open')) close(); else open();
        });
    }


    // Gives a section body the same bar as Account Master's accordion sections (icon, title, status chip, arrow).
    function amAddSectionBar($body, title, noStatus) {
        if (!$body.length) return;
        var $panel = $body.closest('.panel');
        if (!$panel.length) return;
        var $old = $panel.children('.panel-heading');
        if ($old.find('a').length) {                                       // already has a real bar: make it behave/look like ours + status chip
            $old.find('a').addClass('accordion-toggle').attr('data-toggle', 'collapse');
            amInitSectionStatus();
            return;
        }
        $old.remove();                                                    // empty placeholder heading
        var id = $body.attr('id');
        $('<div class="panel-heading"><h4 class="panel-title"><a href="#' + id + '" class="accordion-toggle" data-toggle="collapse" aria-expanded="true"></a></h4></div>')
            .insertBefore($body).find('a').text(title);
        if (noStatus) $panel.attr('data-am-status', 'off');
        amInitSectionStatus();
    }

    // ------------------------------------------------------------------------------------------
    // amSimpleMaster: upgrades a classic "list on the left + one form on the right" master screen
    // (links .add-new/.edit/.delete/.submit/.refresh/.close-btn, #SearchString, a .datashow list of
    //  <div class="card1"><p class="card-title" data-code data-type data-desc>CODE, DESC</p></div>)
    // to the master-screen design WITHOUT touching the screen's own scripts: the original elements are
    // moved (not cloned), so every existing handler keeps working.
    // opts: { title, subtitle, icon, headers: ['Code','Description'] }
    // ------------------------------------------------------------------------------------------
    function amSimpleMaster(opts) {
        opts = opts || {};
        var headers = opts.headers || ['Code', 'Description'];
        var $row = $('.row.content').first();
        if (!$row.length) return;
        var $oldBar = $('.card-header').first();
        // the old wrapper = lowest ancestor that holds both the old toolbar and the list/form row
        var $oldWrap = $oldBar.parents().filter(function () { return $.contains(this, $row[0]); }).first();
        if (!$oldWrap.length) $oldWrap = $row.closest('.container');

        var $page = $('<div class="am-page am-simple"></div>').insertBefore($oldWrap.length ? $oldWrap : $row);

        // header + toolbar (the original buttons are moved here)
        var $header = $('<div class="am-header"></div>').appendTo($page);
        $header.append(
            '<div class="am-title"><span class="am-title-icon"><i class="fa ' + (opts.icon || 'fa-th-list') + '"></i></span><div>' +
            '<h4></h4><small></small></div></div>');
        $header.find('h4').text(opts.title || document.title);
        $header.find('small').text(opts.subtitle || '');
        var $tb = $('<div class="am-toolbar"></div>').appendTo($header);
        $oldBar.find('a').each(function () {
            var $a = $(this).addClass('am-btn');
            var $i = $a.children('i').first();
            if ($a.hasClass('refresh')) { $i.attr('class', 'fa fa-undo'); }
            if ($a.hasClass('back') && !$.trim($a.text())) {              // icon-only Back -> Close, like the other masters
                $i.attr('class', 'fa fa-times'); $a.append(' Close');
                if (!$a.attr('href') || $a.attr('href') === '#') $a.addClass('am-close-menu');
            }
            if ($a.hasClass('delete')) { $a.addClass('am-btn-danger'); }
            if ($.trim($a.text()) === 'Add') {
                $a.contents().filter(function () { return this.nodeType === 3; }).remove();
                $a.append(' New');
            } else if ($i.length) { $i.after(' '); }
            $tb.append($a);
        });
        $tb.append('<span class="am-mode" id="amMode">VIEW</span>');
        $page.append('<div class="am-nav-strip" id="amNavStrip" title="Show menu"></div>');

        // body: list card + detail card
        var $body = $row.addClass('am-body').appendTo($page);
        var $side = $body.children('.sidenav').first().addClass('am-list-card').removeClass('hidden-xs col-sm-3');
        var $detail = $body.children().not($side).first().addClass('am-detail').removeClass('col-12 col-sm-9');
        if (!$detail.find('#panelBodyOne').length) {
            // screens without an accordion (e.g. Group Type): put their content into the same section card
            var $wrap = $('<div class="card-block accordion-block"><div id="accordion" class="panel-group"><div class="panel"><div id="panelBodyOne" class="panel-collapse collapse show"><div class="panel-body"></div></div></div></div></div>');
            $wrap.find('.panel-body').append($detail.contents());
            $detail.append($wrap);
        }
        $detail.find('.card-block').first().addClass('account-master-accordion');
        amAddSectionBar($detail.find('#panelBodyOne').first(), opts.section || 'General');

        var $search = $side.find('#SearchString').first();
        $search.attr('placeholder', 'Search').removeAttr('style').attr('autocomplete', 'off');
        $('<div class="am-search"></div>').insertBefore($search.parent()).append($search).append('<i class="fa fa-search"></i>');
        var $list = $side.find('.datashow').first().removeAttr('style').removeClass('text-center');

        var $head = $('<div class="am-grid-head"></div>').insertBefore($list);
        headers.forEach(function (h) { $head.append($('<span></span>').text(h)); });
        var $foot = $('<div class="am-grid-foot">Showing 0</div>').insertAfter($list);

        function decorate() {
            $list.find('p.card-title').not('.am-dec').each(function () {
                var $p = $(this), t = $p.text(), k = t.indexOf(', ');
                var a = k >= 0 ? t.substring(0, k) : t, b = k >= 0 ? t.substring(k + 2) : '';
                $p.addClass('am-dec am-item-link').empty()
                    .append($('<span class="am-c1"></span>').text(a))
                    .append($('<span class="am-c2"></span>').text(b))
                    .attr('title', t);
            });
            $foot.text('Showing ' + $list.find('p.card-title.am-dec').length);
        }
        decorate();
        new MutationObserver(decorate).observe($list[0], { childList: true, subtree: true });

        $(document).on('click', '.am-close-menu', function (e) {     // Close on screens whose old Back link had no handler
            e.preventDefault();
            window.location.href = opts.closeUrl || '../Menu/Index';
        });

        // selection highlight + mode badge
        $(document).on('click', '.datashow p.card-title', function () {
            $('.datashow p.card-title.active').removeClass('active');
            $(this).addClass('active');
            amSetMode('view');
        });
        $(document).on('click', '.add-new', function () { amSetMode('new'); $('.datashow p.card-title.active').removeClass('active'); });
        $(document).on('click', '.edit', function () { amSetMode('edit'); });
        $(document).on('click', '.refresh', function () { amSetMode('view'); });

        // hide what is left of the old screen (empty toolbar card, old centred title)
        $oldWrap.hide();
        $oldWrap.prevAll('div').filter(function () {
            return $(this).children().length === 1 && $(this).children('b').length === 1;
        }).hide();

        amInitNavHide();
    }

    window.amAddSectionBar = amAddSectionBar;
    window.amSimpleMaster = amSimpleMaster;


    // ------------------------------------------------------------------------------------------
    // amFormMaster: upgrades a screen that has no left record list (a settings form, a rights table,
    // a paged table with its own pop-up form) to the master-screen design: header + slim toolbar +
    // one detail card. Existing buttons / content are MOVED (not cloned), so their handlers keep working.
    // opts: { title, subtitle, icon,
    //         before:  selector the new page is inserted before,
    //         content: selector(s) moved into the card,
    //         buttons: selector(s) of existing buttons moved into the toolbar, in order,
    //         hide:    selector(s) hidden afterwards (old title / empty wrappers),
    //         closeUrl: adds a Close button that goes there }
    // ------------------------------------------------------------------------------------------
    function amFormMaster(opts) {
        opts = opts || {};
        var list = function (v) { return v == null ? [] : (Array.isArray(v) ? v : [v]); };
        var $before = $(opts.before).first();
        if (!$before.length) return;

        var $page = $('<div class="am-page am-simple am-formpage"></div>').insertBefore($before);
        var $header = $('<div class="am-header"></div>').appendTo($page);
        $header.append(
            '<div class="am-title"><span class="am-title-icon"><i class="fa ' + (opts.icon || 'fa-cog') + '"></i></span><div>' +
            '<h4></h4><small></small></div></div>');
        $header.find('h4').text(opts.title || document.title);
        $header.find('small').text(opts.subtitle || '');
        var $tb = $('<div class="am-toolbar"></div>').appendTo($header);

        if (opts.closeUrl) {
            $('<a href="' + opts.closeUrl + '" class="am-btn am-close"><i class="fa fa-times"></i> Close</a>').appendTo($tb);
        }
        list(opts.buttons).forEach(function (sel) {
            $(sel).each(function () {
                var $b = $(this);
                var $form = $b.closest('form');
                if ($b.is('button[type=submit], input[type=submit]') && $form.length && $form.attr('id')) {
                    $b.attr('form', $form.attr('id'));    // keeps submitting its form after being moved out of it
                }
                $b.removeClass('btn btn-sm btn-info btn-success btn-secondary btn-danger btn-save btn-reset ml-2 btn-mini')
                  .addClass('am-btn');
                if (!$b.children('i').length) {
                    var t = $.trim($b.text()).toLowerCase();
                    var ic = t.indexOf('save') === 0 ? 'fa-floppy-o' : t.indexOf('revert') === 0 || t.indexOf('reset') === 0 ? 'fa-undo'
                           : t.indexOf('close') === 0 ? 'fa-times' : t.indexOf('add') === 0 ? 'fa-plus' : '';
                    if (ic) $b.prepend('<i class="fa ' + ic + '"></i> ');
                }
                $tb.append($b);
            });
        });
        $tb.find('.am-btn').each(function () {                              // 'Add New' -> 'New'
            var $b = $(this);
            if (/^add new$/i.test($.trim($b.text()))) { $b.contents().filter(function () { return this.nodeType === 3; }).last().replaceWith(' New'); }
        });
        var $close = $tb.find('.close-btn, .am-close, #btnPrev').first();   // Close is always the first button
        if ($close.length) $tb.prepend($close);
        $tb.append('<span class="am-mode" id="amMode">VIEW</span>');
        $page.append('<div class="am-nav-strip" id="amNavStrip" title="Show menu"></div>');

        var $card = $('<section class="am-detail am-formcard account-master-accordion"></section>').appendTo($page);
        var $sec = $('<div id="accordion" class="panel-group"><div class="panel"><div id="panelBodyOne" class="panel-collapse collapse show"><div class="panel-body"></div></div></div></div>').appendTo($card);
        list(opts.content).forEach(function (sel) { $sec.find('.panel-body').append($(sel)); });
        amAddSectionBar($sec.find('#panelBodyOne'), opts.section || 'Details', opts.status === false);

        list(opts.hide).forEach(function (sel) { $(sel).hide(); });

        amInitNavHide();
    }

    window.amFormMaster = amFormMaster;

    window.amGridSelect = amGridSelect;
    window.amSectionStatus = amSectionStatus;
    window.amInitSectionStatus = amInitSectionStatus;
    window.amSetMode = amSetMode;
    window.amInitNavHide = amInitNavHide;
})(window, jQuery);
