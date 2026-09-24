// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.


// =========================================================
// ASTRA REDESIGN — helper global modal & toast
// (dibutuhkan oleh Index, History, Calendar, Submission, Verification, dll)
// =========================================================
(function () {
    function ensureShell() {
        if ($('#astraModal').length) return;

        $('body').append(
            '<div class="astra-modal-backdrop" id="astraModalBackdrop"></div>' +
            '<div class="astra-modal" id="astraModal">' +
            '<div class="astra-modal-header">' +
            '<h4 id="astraModalTitle"></h4>' +
            '<button type="button" class="astra-modal-close" id="astraModalClose">&times;</button>' +
            '</div>' +
            '<div class="astra-modal-body" id="astraModalBody"></div>' +
            '<div class="astra-modal-footer" id="astraModalFooter"></div>' +
            '</div>' +
            '<div class="astra-toast-container" id="astraToastContainer"></div>'
        );
    }

    $(function () {
        ensureShell();

        $(document).on('click', '#astraModalClose, #astraModalBackdrop', function () {
            window.fnCloseModal();
        });
    });

    window.fnOpenModal = function (title, footerHtml) {
        ensureShell();
        $('#astraModalTitle').text(title || '');
        $('#astraModalBody').html('');
        $('#astraModalFooter').html(footerHtml || '');
        $('#astraModalBackdrop').fadeIn(150);
        $('#astraModal').fadeIn(150);
    };

    window.fnCloseModal = function () {
        $('#astraModal').fadeOut(150);
        $('#astraModalBackdrop').fadeOut(150);
    };

    window.fnToast = function (message, type) {
        ensureShell();
        type = type || 'info';

        var $toast = $('<div class="astra-toast astra-toast-' + type + '"></div>').text(message || '');
        $('#astraToastContainer').append($toast);

        setTimeout(function () { $toast.addClass('show'); }, 10);
        setTimeout(function () {
            $toast.removeClass('show');
            setTimeout(function () { $toast.remove(); }, 300);
        }, 3000);
    };

    window.fnPost = function (url, data, onSuccess) {
        $.post(url, data)
            .done(function (res) {
                if (res && res.success === false) {
                    window.fnToast(res.message || 'Gagal memproses permintaan.', 'error');
                    return;
                }
                window.fnToast((res && res.message) || 'Berhasil.', 'success');
                if (typeof onSuccess === 'function') onSuccess(res);
            })
            .fail(function () {
                window.fnToast('Terjadi kesalahan pada server.', 'error');
            });
    };

    window.fnLoadPartial = function (url, title, footerHtml) {
        window.fnOpenModal(title, footerHtml);
        $('#astraModalBody').html('<p>Memuat form...</p>');

        $.get(url)
            .done(function (html) {
                $('#astraModalBody').html(html);
            })
            .fail(function () {
                $('#astraModalBody').html('<p class="field-error">Gagal memuat form.</p>');
            });
    };

})();