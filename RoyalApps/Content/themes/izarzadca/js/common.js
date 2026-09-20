function redirectToTab(actionName) {
    $(document).ready(function () {
        if (actionName != null) {
            if ($('#' + actionName).length > 0) {
                $("#" + actionName).trigger("click");
            }
        }
    });
}

function goBackToCounters(url, element)
{
    $('#' + element).load(url);
}

function switchRole(ajaxUrl)//, newUrl)
{
    try {
        $.ajax({
            url: ajaxUrl,
            type: 'POST'
            /*
            success: function () {
                windows.location.href = newUrl;
                //window.location.reload(true);
            }*/
        })
    } catch (err) {
        console.error(err.message);
    }
}

function reloadCounters(ajaxUrl, formElement, domElement)
{
    $("#loading").css("display", "inline");

    try {
        $.ajax({
            url: ajaxUrl,
            type: 'POST',
            data: { selectedLocalId : $('#' + formElement).val() },
            success: function(callBack)
            {
                $(domElement).html(callBack);
            }
        });
    } catch (err) {
        console.error(err.message);
    }
}

function changeCommunity(ajaxUrl, formElement)
{
    try {
        //alert($('#' + formElement).val());
        $.ajax({
            
            url: ajaxUrl,
            type: 'POST',
            data: { communityId: $('#' + formElement).val() },
            success: function (data) {
                window.location.reload(true);
            }
        })
    } catch (err) {
        console.error(err.message);
    }
}

function sendForm(domElement, ajaxUrl, formElement, callBackFunction) {
	try {
		if (domElement != undefined || (ajaxUrl != undefined || ajaxUrl != '') || formElement != undefined) {
			//showLoadWindow();
			$.ajax({
				url: ajaxUrl,
				type: 'POST',
				data: $(formElement).serialize(),
				success: function (callBack) {
					$(domElement).html(callBack);
					if (callBackFunction) {
						callBackFunction(callBack)
					}
					//closeLoadPopup();
				}
			})
		} else {
			throw "One of the param is empty!";
		}
	} catch (err) {
		console.error('iZarzadca-Js-Api: Found an error ( ' + err.message + ' ) check your scripts;');
	}
}

/**
 * Funkcja uruchamia własność prealodera
 *
 * @param string title tytuł komunikatu
 * @param string message treść komunikatu
 */
function showLoadWindow(title, message) {
    if (title == undefined) {
        title = 'Proszę czekać'
    }
    if (message == undefined) {
        message = 'Trwa przetwarzanie danych, okienko zamknie się automatycznie...'
    }
    $('body').append('<div style="background: none repeat scroll 0 0 #000000; height: 100%; left: 0; opacity: 0.4; position: fixed; top: 0; width: 100%; z-index: 999999; top: 0; left: 0;" id="waitBackground"></div><div id="waitPopup" class="popup-login" style="z-index: 999999;"><h2>' + title + '</h2><p class="text">' + message + '</p><image src="/Content/themes/royalapps/images/preloader.gif" /></div>');
}

/**
 * Funkcja zamyka własność prealodera
 *
 */
function closeLoadPopup() {
    $('#waitBackground').remove();
    $('#waitPopup').remove();
}

// funkcja dla przycisku Anuluj w popupie - usuwanie
function clearPopupContainer() {
    $("#popup-container").html("");
    return false;
}

// sprawdzenie czy popup juz istnieje - powoduje to uniemożliwienie wywołania kolejnego popupa
function checkIfPopupExists() {
    if ($("#popup-container").html().length > 0)
    {
        return false;
    }
}

function popupComplete(data)
{
    var content = JSON.parse(data.responseText);    

    if (content.status == 1) {
        // zapisanie informacji o istnieniu zmian potrzebnych do odświeżenia
        $("#changes").val(1);
        $("#popup-save-button").remove();
        $(".popup-status").css("color", "#0068ca");
    }
    else {
        $(".popup-status").css("color", "red");
    }

    $('#loading img').hide();
    $(".popup-status").html(content.message);    
}

function showRefreshPopup() {
    $('#popup-container').html("").append('<div id="info-popup"></div>');
    $('#info-popup').html("Prosze czekac, trwa odswiezanie listy...");
    $('#popup-container').show();
}

function hideRefreshPopup() {
    $('#popup-container').hide().html("");
}

function showLoadFormPopup() {
    $('#popup-container').html("").append('<div id="info-popup"></div>');
    $('#info-popup').html("Prosze czekac, trwa ladowanie formularza...");
    $('#popup-container').show();
}

// przeładowanie karty w zakładce po aktualizacji danych
function reloadTab(ajaxUrl, domElement) {
    try {
        return $.ajax({
            url: ajaxUrl,
            type: 'POST',
            success: function (callBack) {
                $(domElement).html(callBack);
                return false;
            }
        });                              
    } catch (err) {
        console.error(err.message);
    }
}

// odliczanie do wylogowania

var countDownTime = 600; // 1 minuta

function countDown(logOffUrl) {

    $("#countdown").html(Math.floor(countDownTime / 60) + ":" + ("0" + (countDownTime % 60)).slice(-2));

    var counter = setInterval(function () { timer(logOffUrl); }, 1000);
}

function timer(logOffUrl)
{  
    if (countDownTime > 0)
    {
        countDownTime--;
    }
    else
    {
        window.location.href = logOffUrl;
    }

    if (countDownTime <= 60) {
        $("#countdown").css("color", "red");
    }

    $("#countdown").html(Math.floor(countDownTime / 60) + ":" + ("0" + (countDownTime % 60)).slice(-2));
}

function clearPopupDiv()
{
    $("#popup-container").html("");
}


function setSessionCalendarDate(ajaxUrl, action)
{
    try {
        if (ajaxUrl != undefined && ajaxUrl != '') {
            showLoadWindow();
            $.ajax({
                url: ajaxUrl,
                type: 'POST',
                data: 'action=' + action,
                success: function (callBack) {
                    closeLoadPopup();
                }
            });
        }
    } catch (err) {
        console.error('iZarzadca-Js-Api: Found an error ( ' + err.message + ' ) check your scripts;');
    }
}


/**
 * Funkcja rejestrująca wywołanie druku w MD
 *
 * @param string adres url linku do wywołania
 */
function registratonPrintMD(ajaxUrl)
{
    try {
        return $.ajax({
            url: ajaxUrl,
            type: 'POST',
            success: function (callBack) {
                return false;
            }
        });
    } catch (err) {
        console.error(err.message);
    }
}

function convertAmountColumnSearch(inputId, colonToDot) {
    var amount = $("#" + inputId).val(); {
        // Sprawdzenie czy wartość jest liczbą
        if (amount.toString().search(/^[0-9]+(.|,)?([0-9]+)?$/) != -1) {
            if (colonToDot) {
                if (amount.indexOf(",") != -1) {
                    $("#" + inputId).val(amount.replace(",", "."));
                }
            }
            else {
                if (amount.indexOf(".") != -1) {
                    $("#" + inputId).val(amount.replace(".", ","));
                }
            }
        }
    }
}