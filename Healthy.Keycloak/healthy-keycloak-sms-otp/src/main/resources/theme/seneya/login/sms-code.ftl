<#import "template.ftl" as layout>
<@layout.registrationLayout displayMessage=true; section>
    <#if section = "header">
        ${msg("smsCodeTitle")}
    <#elseif section = "form">
        <p>${msg("smsCodeInstruction", phone!'')}</p>
        <form id="kc-sms-code-form" class="${properties.kcFormClass!}" action="${url.loginAction}" method="post">
            <div class="${properties.kcFormGroupClass!}">
                <label for="code" class="${properties.kcLabelClass!}">${msg("smsCodeLabel")}</label>
                <input id="code" name="code" type="text" class="${properties.kcInputClass!}" autofocus autocomplete="one-time-code"
                       inputmode="numeric" pattern="[0-9]{6}" maxlength="6" />
            </div>
            <div id="kc-form-buttons" class="${properties.kcFormGroupClass!}">
                <input class="${properties.kcButtonClass!} ${properties.kcButtonPrimaryClass!} ${properties.kcButtonBlockClass!} ${properties.kcButtonLargeClass!}"
                       type="submit" value="${msg("smsValidate")}" />
            </div>
            <div class="${properties.kcFormGroupClass!}">
                <button class="${properties.kcButtonClass!} ${properties.kcButtonDefaultClass!}" type="submit" name="resend" value="true"
                        formnovalidate>${msg("smsResend")}</button>
                <button class="${properties.kcButtonClass!} ${properties.kcButtonDefaultClass!}" type="submit" name="change" value="true"
                        formnovalidate>${msg("smsChangeNumber")}</button>
            </div>
        </form>
    </#if>
</@layout.registrationLayout>
